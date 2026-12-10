using ApiClients;
using ApiClients.Models;
using OpenSpritpreise.Services;
using OpenSpritpreise.Store;
using OpenSpritpreise.ViewModels;
using SettingsHandling;
using SettingsHandling.Models;
using Xunit;

namespace OpenSpritpreise.Tests;

// Regression: opening the map ("Auf Karte wählen") overwrote the exact map
// coordinates with a fresh forward geocoding of the address fields. Street-less
// places then fell back to a town-centre point and the pin jumped kilometres
// away (reported 2026-12-10: "Am Kraftswehr, 91154 Roth", pin 49.23325/11.084206
// re-opened ~2.5 km east in the woods).
public class AddressSelectionLocationPickerTests
{
    private static readonly Coords ExactPin = new(49.23325, 11.084206);

    // Real Nominatim forward hit for "Roth, 91154" (~2.5 km east of the pin).
    private static readonly Coords TownPoint = new(49.2368842, 11.1181016);

    private sealed class FakeMapClient : IMapClient
    {
        public int GetCoordsCalls;
        public Coords? ForwardResult;
        public Address? ReverseResult;

        public Task<Coords?> GetCoordsAsync(Address address, CancellationToken cancellationToken = default)
        {
            GetCoordsCalls++;
            return Task.FromResult(ForwardResult);
        }

        public Task<Address?> GetAddressAsync(Coords coords, CancellationToken cancellationToken = default) =>
            Task.FromResult(ReverseResult);

        public Task<List<Suggestion>> SuggestAsync(
            string query, CancellationToken cancellationToken = default, Coords? biasAround = null) =>
            Task.FromResult(new List<Suggestion>());

        public Task<List<Suggestion>> SearchFullTextAsync(string query, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Suggestion>());
    }

    private sealed class FakeGasPrices : IOpenSpritpreiseClient
    {
        public Task<List<Station>?> GetStationsAsync(
            string apiKey, Coords coords, int radius, CancellationToken cancellationToken = default) =>
            Task.FromResult<List<Station>?>(new List<Station>());
    }

    private sealed class FakeSettingsReader : ISettingsReader
    {
        public Settings Data = new();
        public Task<Settings?> ReadAsync() => Task.FromResult<Settings?>(Data);
    }

    private sealed class FakeSettingsWriter : ISettingsWriter
    {
        public Settings? Written;
        public Task WriteAsync(Settings? settings)
        {
            Written = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class DummyViewModel : ViewModelBase
    {
        public override void Dispose() { }
    }

    private static AddressSelectionViewModel CreateVm(
        AppStateStore store,
        FakeMapClient mapClient,
        FakeSettingsReader settingsReader,
        FakeSettingsWriter settingsWriter)
    {
        var navigation = new NavigationService<MainNavigationStore>(
            new MainNavigationStore(),
            _ => new DummyViewModel(),
            _ => new OpenSpritpreise.PageTransitions.CustomCrossFadePageTransition());

        return new AddressSelectionViewModel(
            mapClient, new FakeGasPrices(), store, settingsReader, settingsWriter, navigation);
    }

    // The constructor fires InitializeAsync (fake-backed, immediate); give it
    // time to finish before touching the VM.
    private static Task SettleAsync() => Task.Delay(300);

    [Fact]
    public async Task LocationPicker_KeepsExactMapCoords_WhenSet()
    {
        var store = new AppStateStore { CoordsFromMapClient = ExactPin };
        var mapClient = new FakeMapClient
        {
            // Reverse geocoding of the pin returns city/postcode but no street
            // (Nominatim geocodejson for 49.23325/11.084206 has no "street").
            ReverseResult = new Address(null, "Roth", "91154"),
            ForwardResult = TownPoint,
        };
        var reader = new FakeSettingsReader();
        var writer = new FakeSettingsWriter();

        var vm = CreateVm(store, mapClient, reader, writer);
        await SettleAsync();

        await vm.LocationPickerCommand.ExecuteAsync(null);

        // The pin the user picked is authoritative: no forward geocoding may
        // replace it, and the settings must keep the exact coordinates.
        Assert.Same(ExactPin, store.CoordsFromMapClient);
        Assert.Equal(0, mapClient.GetCoordsCalls);
        Assert.Equal(ExactPin.Latitude, writer.Written?.LastKnownLatitude);
        Assert.Equal(ExactPin.Longitude, writer.Written?.LastKnownLongitude);
    }

    [Fact]
    public async Task LocationPicker_GeocodesFields_WhenNoCoordsSet()
    {
        var store = new AppStateStore();
        var mapClient = new FakeMapClient { ForwardResult = TownPoint };
        var reader = new FakeSettingsReader();
        var writer = new FakeSettingsWriter();

        var vm = CreateVm(store, mapClient, reader, writer);
        await SettleAsync();
        vm.Street = "Hauptstraße 1";
        vm.City = "Roth";
        vm.PostalCode = "91154";

        await vm.LocationPickerCommand.ExecuteAsync(null);

        // No coordinates yet: the fields are the only source, geocoding stays.
        // (Settings keep LastKnown* null here — SaveCurrentAddressAsync runs
        // before the geocoding and finds no coordinates; pre-existing behavior.)
        Assert.Equal(1, mapClient.GetCoordsCalls);
        Assert.Equal(TownPoint, store.CoordsFromMapClient);
    }
}