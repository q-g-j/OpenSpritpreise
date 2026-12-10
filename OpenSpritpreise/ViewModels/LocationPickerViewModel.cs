using System;
using System.Linq;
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
using Serilog;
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
    private CancellationTokenSource? _suggestCts;
    private CancellationTokenSource? _searchCts;
    private DateTime _photonBreakerUntilUtc = DateTime.MinValue;
    private DateTime _lastFallbackSearchUtc = DateTime.MinValue;
    private bool _suppressSuggestOnce;
    private bool _searchBoxHasFocus;
    private bool _suggestionsDismissed;

    #endregion private fields

    #region bindable properties

    [ObservableProperty] private bool _applyButtonIsEnabled;
    [ObservableProperty] private bool _backButtonIsVisible = true;
    [ObservableProperty] private MapControl? _mapControlObj;
    [ObservableProperty] private string? _searchQuery;
    [ObservableProperty] private string? _searchErrorText;
    [ObservableProperty] private bool _searchInProgress;

    [ObservableProperty] private bool _showSuggestions;

    public bool HasSearchError => !string.IsNullOrWhiteSpace(SearchErrorText);

    // Drives the clear (X) button next to the search button: only shown while
    // the search box holds text.
    public bool HasSearchQuery => !string.IsNullOrWhiteSpace(SearchQuery);

    partial void OnSearchErrorTextChanged(string? value)
    {
        OnPropertyChanged(nameof(HasSearchError));
    }

    partial void OnHasSuggestionsChanged(bool value)
    {
        RecomputeShowSuggestions();
    }

    partial void OnSearchInProgressChanged(bool value)
    {
        RecomputeShowSuggestions();
    }

    public ObservableCollection<Suggestion> Suggestions { get; } = new();

    [ObservableProperty] private bool _hasSuggestions;

    partial void OnSearchQueryChanged(string? value)
    {
        SearchErrorText = null;
        OnPropertyChanged(nameof(HasSearchQuery));
        if (_suppressSuggestOnce)
        {
            // Filled from an unambiguous search result — do not typeahead on it.
            _suppressSuggestOnce = false;
            return;
        }
        _ = SuggestDebouncedAsync(value);
    }

    // Clears the search box (X button next to the search button). The emptied
    // query runs through the normal typeahead path, which yields no suggestions
    // below two characters, so the list closes on its own.
    [RelayCommand]
    private void ClearSearch() => SearchQuery = string.Empty;

    [RelayCommand]
    private void SuggestionSelected(Suggestion? suggestion)
    {
        if (suggestion == null) return;

        // The user picked from the suggestions — any running full-text search
        // is stale and must not overwrite the choice when it lands, and the
        // list closes (focusing the search box reopens it).
        _searchCts?.Cancel();
        DismissSuggestions();

        PinAndZoomTo(suggestion.Coords);

        _appStateStore!.CoordsFromMapClient = suggestion.Coords;
        ApplyButtonIsEnabled = true;

        // The pin moved: the cached list belonged to the old one.
        Suggestions.Clear();
        HasSuggestions = false;

        // The chosen address fills the search box (same as an unambiguous
        // search); typeahead must not fire on the filled value.
        _suppressSuggestOnce = true;
        SearchQuery = suggestion.AddressLine ?? suggestion.Label;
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
        // Leaving the picker must not leave anything running: full-text search
        // and typeahead are both cancelled.
        _searchCts?.Cancel();
        _suggestCts?.Cancel();
        OnBackPressed();
    }

    // Full-text search via Nominatim (Photon serves the typeahead only and has
    // had multi-day outages). An unambiguous result sets the pin, zooms to it
    // and fills the resolved address into the search box — the user confirms
    // with "Übernehmen". Several results open as suggestions with the closest
    // match pinned; nothing found shows an error. Triggered by Enter in the
    // search box and by the search button next to it; runs behind a loading
    // overlay that the Back button can cancel.
    [RelayCommand]
    private Task Search() => SearchInternalAsync();

    [RelayCommand]
    private async Task EnterPressed(object? sender)
    {
        var e = sender as KeyEventArgs;
        if (e?.Key is not (Key.Enter or Key.Return)) return;
        await SearchInternalAsync();
    }

    private async Task SearchInternalAsync()
    {
        var query = SearchQuery?.Trim();
        if (string.IsNullOrWhiteSpace(query) || query.Length < 2)
        {
            SearchErrorText = "Bitte mindestens zwei Zeichen eingeben.";
            return;
        }

        _suggestCts?.Cancel();
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        SearchErrorText = null;
        SearchInProgress = true;

        try
        {
            var results = SortByDistance(await _mapClient!.SearchFullTextAsync(query, cts.Token));

            if (results.Count == 0)
            {
                // Stale suggestions from the previous query must not linger
                // next to the "nothing found" message.
                Suggestions.Clear();
                HasSuggestions = false;
                SearchErrorText = "Keine Adresse gefunden.";
                return;
            }

            _appStateStore!.CoordsFromMapClient = results[0].Coords;
            ApplyButtonIsEnabled = true;
            PinAndZoomTo(results[0].Coords);

            // The pin moved to the best match: drop the old cached list.
            Suggestions.Clear();
            HasSuggestions = false;

            if (results.Count == 1)
            {
                // Unambiguous match: fill the resolved address into the search
                // box and stay on the map.
                _suppressSuggestOnce = true;
                SearchQuery = results[0].AddressLine ?? results[0].Label;
                HasSuggestions = false;
                return;
            }

            Suggestions.Clear();
            foreach (var suggestion in results)
            {
                Suggestions.Add(suggestion);
            }

            HasSuggestions = true;

            // Fresh results are a fresh intent: a dismissal resets.
            _suggestionsDismissed = false;
            RecomputeShowSuggestions();
        }
        catch (OperationCanceledException)
        {
            // Superseded or cancelled via Back — navigation may follow.
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Full-text search failed.");
            SearchErrorText = "Suche fehlgeschlagen.";
        }
        finally
        {
            // Only the current search clears the overlay: a superseded search
            // (user pressed Enter again) must not hide it mid-flight.
            if (_searchCts == cts)
                SearchInProgress = false;
        }
    }

    #endregion commands

    #region private methods

    private void OnTapped(object? _, TappedEventArgs e)
    {
        // While results are open, the map tap only closes the list — no pin,
        // no coordinate change, no other map interaction.
        if (HasSuggestions && !_suggestionsDismissed)
        {
            DismissSuggestions();
            e.Handled = true;
            return;
        }

        var tapPosition = e.GetPosition(MapControlObj).ToScreenPosition();
        var mapInfo = MapControlObj!.GetMapInfo(tapPosition, MapControlObj.Map.Layers);

        if (mapInfo?.WorldPosition == null) return;
        PlacePin(mapInfo.WorldPosition!);

        var pos = SphericalMercator.ToLonLat(mapInfo.WorldPosition!);
        var coords = new Coords(pos.Y, pos.X);
        _appStateStore!.CoordsFromMapClient = coords;
        ApplyButtonIsEnabled = true;

        // The pin moved: the cached list belonged to the old one.
        Suggestions.Clear();
        HasSuggestions = false;

        e.Handled = true;
    }

    // Visibility rule: suggestions show only while the search box has focus,
    // results are non-ambiguous and no search runs. Suggestion click, map tap
    // and Escape dismiss; focusing the box or fresh results reopen.
    private void RecomputeShowSuggestions()
    {
        ShowSuggestions = _searchBoxHasFocus && HasSuggestions && !SearchInProgress && !_suggestionsDismissed;
    }

    // The view's code-behind forwards these search-box events here.
    public void SearchBoxGotFocus()
    {
        _searchBoxHasFocus = true;
        _suggestionsDismissed = false;
        RefreshSuggestionsOnReopen();
        RecomputeShowSuggestions();
    }

    public void SearchBoxLostFocus()
    {
        _searchBoxHasFocus = false;
        RecomputeShowSuggestions();
    }

    public void SearchBoxPointerPressed()
    {
        _searchBoxHasFocus = true;
        _suggestionsDismissed = false;
        RefreshSuggestionsOnReopen();
        RecomputeShowSuggestions();
    }

    public void DismissSuggestions()
    {
        _suggestionsDismissed = true;
        RecomputeShowSuggestions();
    }

    // Reopening the list either reuses the cache (pin unchanged since the
    // fetch) or loads fresh results behind the loading overlay — a pin move
    // clears the cache, so a stale list never reappears.
    private void RefreshSuggestionsOnReopen()
    {
        if (SearchInProgress || HasSuggestions) return;

        var query = SearchQuery?.Trim();
        if (query != null && query.Length >= 2)
        {
            _ = RefreshSuggestionsWithLoadingAsync(query);
        }
    }

    // Fetches fresh suggestions while SearchInProgress gates the list; the
    // map-view loading screen is disabled for now (redesign pending).
    private async Task RefreshSuggestionsWithLoadingAsync(string query)
    {
        SearchInProgress = true;
        try
        {
            await SuggestDebouncedAsync(query);
        }
        finally
        {
            SearchInProgress = false;
        }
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

        // A known location (from settings or the address fields) opens pinned and zoomed.
        // ZoomToBox needs the control in the visual tree, so defer until attached.
        if (_cachedPoint != null)
        {
            PlacePin(SphericalMercator.FromLonLat(_cachedPoint));
            MapControlObj.AttachedToVisualTree += OnMapAttachedToVisualTree;
        }

        // Disable rotation:
        MapControlObj.Map.Navigator.RotationLock = true;

        MapControlObj.Tapped += OnTapped;
    }

    private void OnMapAttachedToVisualTree(object? sender, EventArgs e)
    {
        MapControlObj!.AttachedToVisualTree -= OnMapAttachedToVisualTree;
        if (_cachedPoint != null)
            PinAndZoomTo(new Coords(_cachedPoint.Y, _cachedPoint.X));
    }

    // Mapsui 5 world units are meters. The old ±0.05 zoom box was meant as
    // degrees and made a 10 cm box — ZoomToBox could not zoom anywhere.
    private const double ZoomBoxHalfExtentMeters = 500.0;

    // Pins and zooms to arbitrary coordinates (suggestion click, unambiguous
    // search, cached location on open).
    private void PinAndZoomTo(Coords coords)
    {
        if (MapControlObj == null) return;

        var (worldX, worldY) = SphericalMercator.FromLonLat(coords.Longitude, coords.Latitude);
        PlacePin(new MPoint(worldX, worldY));

        MapControlObj.Map.Navigator.ZoomToBox(new MRect(
            worldX - ZoomBoxHalfExtentMeters, worldY - ZoomBoxHalfExtentMeters,
            worldX + ZoomBoxHalfExtentMeters, worldY + ZoomBoxHalfExtentMeters));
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
        try
        {
            await ProcessSettingsAndState();
        }
        catch (Exception ex)
        {
            // A failing settings/state read must not leave the picker without a
            // map — open without a cached point instead of staying blank.
            Log.Error(ex, "Loading the last location failed — opening the map without a cached point.");
        }

        SetupMap();
    }

    // Debounced typeahead: waits for a pause in typing, then fetches suggestions.
    // Photon is the primary source; when it fails (it has had multi-day outages)
    // a circuit breaker skips it for 30 s and Nominatim full-text search steps
    // in, throttled to its 1 request/second policy.
    private async Task SuggestDebouncedAsync(string? query)
    {
        _suggestCts?.Cancel();
        // A freshly typed query supersedes any running full-text search.
        _searchCts?.Cancel();
        var cts = new CancellationTokenSource();
        _suggestCts = cts;

        try
        {
            await Task.Delay(350, cts.Token);

            List<Suggestion> suggestions;
            if (DateTime.UtcNow < _photonBreakerUntilUtc)
            {
                suggestions = await FallbackSuggestAsync(query);
            }
            else
            {
                try
                {
                    // Photon timeout capped at 3 s: a hung Photon must not block
                    // suggestions for the full 8 s HTTP timeout before the
                    // Nominatim fallback steps in. Bias radius stays at Photon's
                    // default zoom 12 (city scale) around the current pin.
                    using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                    using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, timeoutCts.Token);
                    suggestions = await _mapClient!.SuggestAsync(
                        query ?? string.Empty, linkedCts.Token, SearchAnchor);
                    _photonBreakerUntilUtc = DateTime.MinValue;
                }
                catch (OperationCanceledException) when (cts.Token.IsCancellationRequested)
                {
                    // Superseded by a newer query — nothing to do.
                    throw;
                }
                catch (Exception ex)
                {
                    // Photon timeout or connection failure (the HTTP client reports
                    // timeouts as OperationCanceledException, so this catch must not
                    // rethrow them): open the breaker and fall back to Nominatim.
                    _photonBreakerUntilUtc = DateTime.UtcNow.AddSeconds(30);
                    Log.Warning(ex, "Photon suggestions failed — falling back to Nominatim.");
                    suggestions = await FallbackSuggestAsync(query);
                }
            }

            if (cts.Token.IsCancellationRequested) return;

            suggestions = SortByDistance(suggestions);
            Suggestions.Clear();
            foreach (var suggestion in suggestions)
            {
                Suggestions.Add(suggestion);
            }

            HasSuggestions = Suggestions.Count > 0;

            // Fresh results are a fresh intent: a dismissal resets.
            _suggestionsDismissed = false;
            RecomputeShowSuggestions();
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer query.
        }
        catch (Exception ex)
        {
            // Suggestion failures must not break the map view — but stay visible.
            Log.Error(ex, "Address suggestions failed.");
        }
    }

    // Nominatim fallback for the typeahead: at most one request per 1.2 s
    // (Nominatim policy: 1 request/second), minimum query length like Photon.
    private async Task<List<Suggestion>> FallbackSuggestAsync(string? query)
    {
        if (query == null || query.Trim().Length < 2) return [];

        if (DateTime.UtcNow - _lastFallbackSearchUtc < TimeSpan.FromSeconds(1.2))
        {
            return [];
        }

        _lastFallbackSearchUtc = DateTime.UtcNow;
        return await _mapClient!.SearchFullTextAsync(query, CancellationToken.None);
    }

    // Anchor for proximity ranking: the last searched/tapped/selected address,
    // preset when the picker opens from the address page. Null = no pin yet.
    private Coords? SearchAnchor => _appStateStore?.CoordsFromMapClient;

    // Great-circle distance in km (haversine).
    private static double DistanceKm(Coords a, Coords b)
    {
        const double earthRadiusKm = 6371.0;
        double dLat = (b.Latitude - a.Latitude) * Math.PI / 180.0;
        double dLon = (b.Longitude - a.Longitude) * Math.PI / 180.0;
        double lat1 = a.Latitude * Math.PI / 180.0;
        double lat2 = b.Latitude * Math.PI / 180.0;
        double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2) * Math.Cos(lat1) * Math.Cos(lat2);
        return 2 * earthRadiusKm * Math.Asin(Math.Sqrt(h));
    }

    // Results closest to the current pin first; without a pin the service
    // ranking stays.
    private List<Suggestion> SortByDistance(List<Suggestion> suggestions)
    {
        var anchor = SearchAnchor;
        if (anchor == null) return suggestions;
        return suggestions
            .OrderBy(s => DistanceKm(anchor, s.Coords))
            .Take(6)
            .ToList();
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