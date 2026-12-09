using ApiClients.Models;
using System;
using System.Text;

namespace OpenSpritpreise.Models;

public class DisplayStation
{
    public DisplayStation(Station station, GasType selectedGasType)
    {
        Name = station.Name ?? string.Empty;
        Brand = string.IsNullOrEmpty(station.Brand) ? Name : station.Brand;
        // Tankerkönig may omit fields; a missing distance sorts last instead of
        // crashing the whole list build (BuildStationsTemp runs fire-and-forget).
        Distance = Math.Round(station.Distance ?? 9999.0, 2);
        Street = station.Street ?? string.Empty;
        if (!string.IsNullOrEmpty(station.Street) && !string.IsNullOrEmpty(station.HouseNumber))
        {
            Street += " " + station.HouseNumber;
        }

        PostalCode = station.PostalCode?.ToString() ?? string.Empty;
        City = station.City ?? string.Empty;
        FullAddress = Street + ", " + PostalCode + " " + City;

        if (station.E5 != 0)
        {
            E5 = station.E5;
        }

        if (station.E10 != 0)
        {
            E10 = station.E10;
        }

        if (station.Diesel != 0)
        {
            Diesel = station.Diesel;
        }

        // Unknown opening state reads as closed (conservative).
        IsOpenBool = station.IsOpen ?? false;

        SelectedFuel = selectedGasType.ToString();

        Price = SelectedFuel switch
        {
            "E5" => E5,
            "E10" => E10,
            "Diesel" => Diesel,
            _ => null
        };

        if (Distance < 1)
        {
            DistanceUnit = "m";
            DistanceInUnit = Distance * 1000;
        }
        else
        {
            DistanceInUnit = Distance;
        }

        // A station may not offer every fuel; thousandths are only shown when
        // a price exists at all.
        E5Thousandth = GetThousandth(E5);
        E10Thousandth = GetThousandth(E10);
        DieselThousandth = GetThousandth(Diesel);
        SelectedFuelThousandth = GetThousandth(Price);
        if (Price is not null)
        {
            // Display keeps whole cents; the thousandth rides along as a
            // superscript. Numeric truncation replaces character slicing,
            // which broke for prices >= 10.
            Price = Math.Truncate(Price.Value * 100) / 100;
        }
    }

    public string Name { get; set; }
    public string Brand { get; set; }
    public double Distance { get; set; }
    public double DistanceInUnit { get; set; }
    public string? DistanceUnit { get; set; } = "km";
    public string Street { get; set; }
    public string PostalCode { get; set; }
    public string City { get; set; }
    public string FullAddress { get; set; }
    public double? Diesel { get; set; }
    public double? E5 { get; set; }
    public double? E10 { get; set; }
    public double? Price { get; set; }
    public string SelectedFuel { get; }
    public bool IsOpenBool { get; }
    public int SelectedFuelThousandth { get; set; }
    public int E5Thousandth { get; set; }
    public int E10Thousandth { get; set; }
    public int DieselThousandth { get; set; }

    private static int GetThousandth(double? price)
    {
        if (price is null) return 0;

        // Round to the third decimal, then take the last digit. The old
        // character-index approach assumed a single digit before the decimal
        // separator and broke for prices >= 10.
        return (int)(Math.Round(price.Value * 1000) % 10);
    }

    public string GetUriData()
    {
        var stringBuilder = new StringBuilder();
        stringBuilder.Append(Name + ", ");
        stringBuilder.Append(Street + ", ");
        stringBuilder.Append(PostalCode + " ");
        stringBuilder.Append(City);
        return Uri.EscapeDataString(stringBuilder.ToString());
    }
}