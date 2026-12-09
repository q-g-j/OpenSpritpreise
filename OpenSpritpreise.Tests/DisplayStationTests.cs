using ApiClients.Models;
using OpenSpritpreise.Models;
using Xunit;

namespace OpenSpritpreise.Tests;

public class DisplayStationTests
{
    private static DisplayStation Make(Station station, string fuel = "E5") =>
        new(station, new GasType(fuel));

    [Fact]
    public void PriceBelowTen_KeepsWholeCentsAndThousandth()
    {
        var d = Make(new Station { E5 = 1.759, Distance = 1 });

        Assert.Equal(1.75, d.Price);
        Assert.Equal(9, d.SelectedFuelThousandth);
    }

    [Fact]
    public void PriceAboveTen_ThousandthIsExtractedNumerically()
    {
        // Character slicing on the formatted price broke here ("12,345"
        // rendered as 12,3 + wrong superscript); the numeric path must hold.
        var d = Make(new Station { E5 = 12.345, Distance = 1 });

        Assert.Equal(12.34, d.Price);
        Assert.Equal(5, d.SelectedFuelThousandth);
    }

    [Fact]
    public void MissingSelectedFuel_LeavesPriceNull()
    {
        var d = Make(new Station { E10 = 1.659, Distance = 1 });

        Assert.Null(d.E5);
        Assert.Null(d.Price);
        Assert.Equal(0, d.SelectedFuelThousandth);
        Assert.Equal(9, d.E10Thousandth);
    }

    [Fact]
    public void OmittedStationFields_FallBackToDefaultsInsteadOfThrowing()
    {
        var d = Make(new Station());

        Assert.Equal(string.Empty, d.Name);
        Assert.Equal(9999.0, d.Distance); // sorts last
        Assert.Equal(string.Empty, d.Street);
        Assert.Equal(string.Empty, d.PostalCode);
        Assert.Equal(string.Empty, d.City);
        Assert.False(d.IsOpenBool); // unknown reads as closed
    }

    [Fact]
    public void DistanceUnderOneKm_IsShownInMeters()
    {
        var d = Make(new Station { Distance = 0.45 });

        Assert.Equal("m", d.DistanceUnit);
        Assert.Equal(450.0, d.DistanceInUnit, 3);
    }

    [Fact]
    public void Brand_FallsBackToName()
    {
        var d = Make(new Station { Name = "TotalEnergies", Distance = 1 });

        Assert.Equal("TotalEnergies", d.Brand);
    }

    [Fact]
    public void SelectedFuel_PicksTheMatchingPrice()
    {
        var d = Make(new Station { E10 = 1.659, Diesel = 1.559, Distance = 1 }, "Diesel");

        Assert.Equal(1.55, d.Price);
        Assert.Equal(9, d.SelectedFuelThousandth);
    }
}