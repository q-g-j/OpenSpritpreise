using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using ApiClients;
using ApiClients.Models;
using Avalonia;
using Avalonia.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using HttpClient;
using CommunityToolkit.Mvvm.Input;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Limiting;
using Mapsui.Nts.Extensions;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using Mapsui.UI.Avalonia;
using Mapsui.UI.Avalonia.Extensions;
using OpenSpritpreise.Extensions;
using OpenSpritpreise.PageTransitions;
using OpenSpritpreise.Services;
using OpenSpritpreise.Store;
using SettingsHandling;

namespace OpenSpritpreise.ViewModels;

public partial class LocationPickerViewModel : ViewModelBase
{
    #region constructors

    public LocationPickerViewModel()
    {
    }

    public LocationPickerViewModel(
        NavigationService<MainNavigationStore> mainNavigationService,
        AppStateStore appStateStore,
        ISettingsReader settingsReader,
        IMapClient mapClient)
    {
        _mainNavigationService = mainNavigationService;
        _appStateStore = appStateStore;
        _settingsReader = settingsReader;
        _mapClient = mapClient;

        ApplyButtonIsEnabled = _appStateStore.CoordsFromMapClient != null;

        if (OperatingSystem.IsAndroid())
        {
            BackButtonIsVisible = false;
        }

        App.GetCurrent().BackPressed += OnBackPressed;

        Initialize().FireAndForget();
    }

    #endregion constructors

    #region private fields

    private readonly NavigationService<MainNavigationStore>? _mainNavigationService;
    private readonly AppStateStore? _appStateStore;
    private readonly ISettingsReader? _settingsReader;
    private readonly IMapClient? _mapClient;
    private GenericCollectionLayer<List<IFeature>>? _pinLayer;
    private MPoint? _cachedPoint;
    private MPoint? _cachedMapPoint;
    private CancellationTokenSource? _suggestCts;

    #endregion private fields

    #region bindable properties

    [ObservableProperty] private bool _applyButtonIsEnabled;
    [ObservableProperty] private bool _backButtonIsVisible = true;
    [ObservableProperty] private MapControl? _mapControlObj;
    [ObservableProperty] private string? _searchQuery;

    public ObservableCollection<Suggestion> Suggestions { get; } = new();

    [ObservableProperty] private bool _hasSuggestions;

    partial void OnSearchQueryChanged(string? value)
    {
        _ = SuggestDebouncedAsync(value);
    }

    [RelayCommand]
    private void SuggestionSelected(Suggestion? suggestion)
    {
        if (suggestion == null) return;

        var (worldX, worldY) = SphericalMercator.FromLonLat(suggestion.Coords.Longitude,
            suggestion.Coords.Latitude);
        var worldPoint = new MPoint(worldX, worldY);
        PlacePin(worldPoint);

        if (MapControlObj != null)
        {
            const double zoomBox = 0.05;
            MapControlObj.Map.Navigator.ZoomToBox(
                new MRect(worldX - zoomBox, worldY - zoomBox, worldX + zoomBox, worldY + zoomBox));
        }

        _appStateStore!.CoordsFromMapClient = suggestion.Coords;
        ApplyButtonIsEnabled = true;
        SearchQuery = string.Empty;
    }

    #endregion bindable properties

    #region commands

    [RelayCommand]
    private void Apply()
    {
        _mainNavigationService?.Navigate<AddressSelectionViewModel, CustomCrossFadePageTransition>();
    }

    [RelayCommand]
    private void Back()
    {
        OnBackPressed();
    }

    #endregion commands

    #region private methods

    private void OnTapped(object? _, TappedEventArgs e)
    {
        var tapPosition = e.GetPosition(MapControlObj).ToScreenPosition();
        var mapInfo = MapControlObj!.GetMapInfo(tapPosition, MapControlObj.Map.Layers);

        if (mapInfo?.WorldPosition == null) return;
        PlacePin(mapInfo.WorldPosition!);

        var pos = SphericalMercator.ToLonLat(mapInfo.WorldPosition!);
        var coords = new Coords(pos.Y, pos.X);
        _appStateStore!.CoordsFromMapClient = coords;
        ApplyButtonIsEnabled = true;
        e.Handled = true;
    }

    private void SetupMap()
    {
        MapControlObj = new MapControl();

        // Add OpenStreeMap Layer:
        MapControlObj.Map.Layers.Add(
            OpenStreetMap.CreateTileLayer(HttpClientRepository.AppUserAgent));

        // Limit viewport size to Germany:
        var germanyPanBounds = GetLimitsOfGermany();
        MapControlObj.Map.Navigator.Limiter = new ViewportLimiterKeepWithinExtent();
        MapControlObj.Map.Navigator.OverridePanBounds = germanyPanBounds;

        // Add pins Layer:
        _pinLayer = new GenericCollectionLayer<List<IFeature>>
        {
            Style = ImageStyles.CreatePinStyle()
        };
        MapControlObj.Map.Layers.Add(_pinLayer);

        // Convert cached world coordinates to map coordinates:
        var pointLonLat = _cachedPoint ?? new MPoint(10.447683, 51.163361);
        _cachedMapPoint = SphericalMercator.FromLonLat(pointLonLat);

        // A known location (from settings or the address fields) opens pinned and zoomed.
        // ZoomToBox needs the control in the visual tree, so defer until attached.
        if (_cachedPoint != null)
        {
            PlacePin(_cachedMapPoint);
            MapControlObj.AttachedToVisualTree += OnMapAttachedToVisualTree;
        }

        // Disable rotation:
        MapControlObj.Map.Navigator.RotationLock = true;

        MapControlObj.Tapped += OnTapped;
    }

    private void OnMapAttachedToVisualTree(object? sender, EventArgs e)
    {
        MapControlObj!.AttachedToVisualTree -= OnMapAttachedToVisualTree;
        ZoomToCachedPoint();
    }

    private void ZoomToCachedPoint()
    {
        if (_cachedMapPoint == null || MapControlObj == null) return;
        const double zoomBox = 0.05;
        MapControlObj.Map.Navigator.ZoomToBox(new MRect(
            _cachedMapPoint.X - zoomBox, _cachedMapPoint.Y - zoomBox,
            _cachedMapPoint.X + zoomBox, _cachedMapPoint.Y + zoomBox));
    }

    private void PlacePin(MPoint mPoint)
    {
        _pinLayer?.Features.Clear();
        _pinLayer?.Features.Add(new GeometryFeature
        {
            Geometry = mPoint.ToPoint()
        });

        _pinLayer?.DataHasChanged();
    }

    // The freshest location wins: the app state store (just geocoded/typed)
    // before the persisted settings.
    private async Task ProcessSettingsAndState()
    {
        if (_appStateStore!.CoordsFromMapClient != null)
        {
            _cachedPoint = new MPoint(_appStateStore.CoordsFromMapClient.Longitude,
                _appStateStore.CoordsFromMapClient.Latitude);
        }
        else
        {
            var settings = await _settingsReader!.ReadAsync();
            if (settings is { LastKnownLatitude: not null, LastKnownLongitude: not null })
            {
                _cachedPoint = new MPoint(settings.LastKnownLongitude.Value, settings.LastKnownLatitude.Value);
            }
        }
    }

    private async Task Initialize()
    {
        await ProcessSettingsAndState();

        SetupMap();
    }

    // Debounced typeahead: waits for a pause in typing, then fetches suggestions.
    private async Task SuggestDebouncedAsync(string? query)
    {
        _suggestCts?.Cancel();
        var cts = new CancellationTokenSource();
        _suggestCts = cts;

        try
        {
            await Task.Delay(350, cts.Token);

            var suggestions = await _mapClient!.SuggestAsync(query ?? string.Empty, cts.Token);
            if (cts.Token.IsCancellationRequested) return;

            Suggestions.Clear();
            foreach (var suggestion in suggestions)
            {
                Suggestions.Add(suggestion);
            }

            HasSuggestions = Suggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer query.
        }
        catch (Exception)
        {
            // Suggestion failures must not break the map view.
        }
    }

    private static MRect GetLimitsOfGermany()
    {
        var (minX, minY) = SphericalMercator.FromLonLat(5.866240, 47.270111);
        var (maxX, maxY) = SphericalMercator.FromLonLat(15.042050, 54.983104);

        // Increase the height to both sides:
        const double extraHeight = 100000.0;
        minY -= extraHeight;
        maxY += extraHeight;

        return new MRect(minX, minY, maxX, maxY);
    }

    private void OnBackPressed()
    {
        _appStateStore!.CoordsFromMapClient = null;
        _mainNavigationService!.Navigate<AddressSelectionViewModel, CustomCrossFadePageTransition>();
    }

    #endregion private methods

    #region public overrides

    public override void Dispose()
    {
        _suggestCts?.Cancel();
        _suggestCts?.Dispose();
        MapControlObj?.Tapped -= OnTapped;
        App.GetCurrent().BackPressed -= OnBackPressed;
    }

    #endregion public overrides
}