using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using ExCSS;
using OpenSpritpreise.Extensions;
using OpenSpritpreise.Models;
using OpenSpritpreise.PageTransitions;
using OpenSpritpreise.Services;
using OpenSpritpreise.Store;
using Serilog;
using SettingsHandling;
using SettingsHandling.Models;

namespace OpenSpritpreise.ViewModels;

public partial class StationListViewModel : ViewModelBase
{
    #region constructors

    public StationListViewModel()
    {
    }

    public StationListViewModel(
        NavigationService<ResultsNavigationStore> resultsNavigationService,
        AppStateStore appStateStore,
        ISettingsReader settingsReader,
        ISettingsWriter settingsWriter)
    {
        _resultsNavigationService = resultsNavigationService;
        _appStateStore = appStateStore;
        _settingsReader = settingsReader;
        _settingsWriter = settingsWriter;

        _gasTypes =
        [
            new GasType("E5"),
            new GasType("E10"),
            new GasType("Diesel")
        ];

        _listBoxFadingDuration = TimeSpan.FromMilliseconds(150);
        _fadeOutTimer = new DispatcherTimer { Interval = _listBoxFadingDuration };
        _fadeInTimer = new DispatcherTimer { Interval = _listBoxFadingDuration };

        _fadeOutTimer.Tick += (_, _) =>
        {
            _fadeOutTimer.Stop();
            ListBoxFadeOut = false;
            SortStations();
            ListBoxFadeIn = true;
            _fadeInTimer.Start();
        };

        _fadeInTimer.Tick += (_, _) =>
        {
            _fadeInTimer.Stop();
            ListBoxFadeIn = false;
            ListBoxGridIsVisible = false;
        };

        InitializeStations().FireAndForget();
    }

    #endregion constructors

    #region private fields

    private readonly ISettingsReader? _settingsReader;
    private readonly ISettingsWriter? _settingsWriter;
    private Settings? _settings;
    private readonly NavigationService<ResultsNavigationStore>? _resultsNavigationService;
    private readonly AppStateStore? _appStateStore;
    private GasType? _gasType;
    private string? _sortBy;
    private bool _isFirstRun = true;
    private readonly DispatcherTimer? _fadeOutTimer;
    private readonly DispatcherTimer? _fadeInTimer;
    private List<DisplayStation>? _stationsTemp;

    #endregion private fields

    #region bindable properties

    [ObservableProperty] private ObservableCollection<DisplayStation>? _stations;
    [ObservableProperty] private int _selectedIndex = -1;
    [ObservableProperty] private int _selectedSortingIndex = -1;
    [ObservableProperty] private int _selectedGasTypeIndex = -1;
    [ObservableProperty] private ObservableCollection<GasType>? _gasTypes;
    [ObservableProperty] private TimeSpan _listBoxFadingDuration;
    [ObservableProperty] private bool _listBoxFadeOut;
    [ObservableProperty] private bool _listBoxFadeIn;
    [ObservableProperty] private bool _listBoxGridIsVisible;
    [ObservableProperty] private bool _openNowOnly;
    [ObservableProperty] private bool _isListInitialized;

    #endregion bindable properties

    #region OnPropertyChanged handlers

    partial void OnSelectedIndexChanged(int value)
    {
        if (ListBoxGridIsVisible) return;
        ListBoxGridIsVisible = true;
        _appStateStore!.SelectedStation = Stations![value];
        _resultsNavigationService!
            .Navigate<StationDetailsViewModel,
                CustomCompositePageTransition<CustomCrossFadePageTransition, SlideLeftPageTransition>>();
    }

    partial void OnSelectedGasTypeIndexChanged(int value)
    {
        if (_isFirstRun) return;

        _gasType = GasTypes![value];

        _stationsTemp = BuildStationsTemp();

        FadeAndSortStations();

        UpdateSettingsAsync().FireAndForget();
    }


    partial void OnSelectedSortingIndexChanged(int value)
    {
        if (_isFirstRun) return;

        _sortBy = value switch
        {
            0 => "Smart",
            1 => "Name",
            2 => "Price",
            3 => "Distance",
            _ => "Smart"
        };

        FadeAndSortStations();

        UpdateSettingsAsync().FireAndForget();
    }

    partial void OnOpenNowOnlyChanged(bool value)
    {
        if (_isFirstRun) return;

        _stationsTemp = BuildStationsTemp();
        FadeAndSortStations();

        UpdateSettingsAsync().FireAndForget();
    }

    #endregion OnPropertyChanged handlers

    #region private methods

    private async Task InitializeStations()
    {
        try
        {
            _sortBy = "Smart";
            _gasType = new GasType("E5");

            // Missing or corrupt settings read as defaults (the reader moves
            // corrupt files aside); never NRE into the fire-and-forget void.
            _settings = await _settingsReader!.ReadAsync() ?? new Settings();

            if (!string.IsNullOrEmpty(_settings.SortBy))
            {
                _sortBy = _settings.SortBy;
            }

            if (!string.IsNullOrEmpty(_settings.GasType))
            {
                _gasType = new GasType(_settings.GasType);
            }

            // Through the generated property so the bound switch updates even when
            // the settings read completes after the view was bound. The
            // _isFirstRun guard keeps this from triggering a rebuild/write.
            OpenNowOnly = _settings.OpenNowOnly;

            var sortingIndex = _sortBy switch
            {
                "Smart" => 0,
                "Name" => 1,
                "Price" => 2,
                "Distance" => 3,
                _ => 0
            };

            // Gas type first: BuildStationsTemp filters by it, and an unknown
            // saved value must fall back to E5 before that happens.
            SelectedGasTypeIndex = SelectGasTypeIndex();
            _stationsTemp = BuildStationsTemp();
            SelectedSortingIndex = sortingIndex;

            FadeAndSortStations();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Tankstellen-Initialisierung fehlgeschlagen.");
        }
        finally
        {
            // Keep the page usable after a failed init: toggles stay live and
            // the filter switch is not disabled forever.
            _isFirstRun = false;
            IsListInitialized = true;
        }
    }

    // Match the saved gas type by name; unknown saved values fall back to E5
    // so the combo and the list never stay empty.
    private int SelectGasTypeIndex()
    {
        var matched = GasTypes!.FirstOrDefault(gt => gt.ToString() == _gasType!.ToString());
        if (matched == null)
        {
            matched = GasTypes![0];
            _gasType = matched;
        }

        return GasTypes!.IndexOf(matched);
    }

    private async Task UpdateSettingsAsync()
    {
        try
        {
            var settings = await _settingsReader!.ReadAsync() ?? new Settings();
            settings.GasType = _gasType!.ToString();
            settings.SortBy = _sortBy;
            settings.OpenNowOnly = OpenNowOnly;
            await _settingsWriter!.WriteAsync(settings);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Settings konnten nicht gespeichert werden.");
        }
    }

    private void FadeAndSortStations()
    {
        if (_isFirstRun || OperatingSystem.IsBrowser())
        {
            SortStations();
            _isFirstRun = false;
            return;
        }

        ListBoxFadeIn = false;
        ListBoxFadeOut = true;
        _fadeOutTimer!.Start();
        ListBoxGridIsVisible = true;
    }

    // Stations offering the selected fuel type, optionally limited to open ones.
    // Only that fuel counts: a rural station with just diesel must not vanish
    // when E5 is selected, and vice versa.
    private List<DisplayStation> BuildStationsTemp()
    {
        return new List<DisplayStation>(
            _appStateStore!.Stations!
                .Where(s => HasSelectedFuel(s))
                .Where(s => !OpenNowOnly || s.IsOpen == true)
                .Select(station => new DisplayStation(station, _gasType!)));
    }

    private bool HasSelectedFuel(ApiClients.Models.Station station) => _gasType!.ToString() switch
    {
        "E5" => station.E5 > 0,
        "E10" => station.E10 > 0,
        "Diesel" => station.Diesel > 0,
        _ => false
    };

    private static double SortKey(DisplayStation s) => s.Price ?? 9999.0;

    private void SortStations()
    {
        _stationsTemp = _sortBy switch
        {
            // Recommended: cheap first, with a distance penalty (0.02 €/km) so a
            // station far away only wins when it is significantly cheaper.
            "Smart" => [.. _stationsTemp!
                .OrderBy(s => SortKey(s) + 0.02 * s.Distance)
                .ThenBy(s => s.Distance)
                .ThenBy(s => s.Brand)],
            "Name" => [.. _stationsTemp!
                .OrderBy(s => s.Brand)
                .ThenBy(SortKey)
                .ThenBy(s => s.Distance)],
            "Price" => [.. _stationsTemp!
                .OrderBy(SortKey)
                .ThenBy(s => s.Distance)
                .ThenBy(s => s.Brand)],
            "Distance" => [.. _stationsTemp!
                .OrderBy(s => s.Distance)
                .ThenBy(SortKey)
                .ThenBy(s => s.Brand)],
            _ => _stationsTemp
        };

        Stations = new ObservableCollection<DisplayStation>(_stationsTemp!);
    }

    #endregion

    #region public overrides

    public override void Dispose()
    {
    }

    #endregion public overrides
}