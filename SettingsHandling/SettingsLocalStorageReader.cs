using System;
using System.Globalization;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using SettingsHandling.Models;
using BrowserInterop;

namespace SettingsHandling;

[SupportedOSPlatform("browser")]
public class SettingsLocalStorageReader : ISettingsReader
{
    public Task<Settings?> ReadAsync()
    {
        Settings? settings = null;

        try
        {
            double.TryParse(
                GetOrEmpty("LastKnownLatitude"), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var lastKnownLatitude);
            double.TryParse(
                GetOrEmpty("LastKnownLongitude"), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var lastKnownLongitude);

            settings = new Settings
            {
                TankerkoenigApiKey = GetOrEmpty("TankerkoenigApiKey"),
                LastKnownStreet = GetOrEmpty("LastKnownStreet"),
                LastKnownPostalCode = GetOrEmpty("LastKnownPostalCode"),
                LastKnownCity = GetOrEmpty("LastKnownCity"),
                LastKnownLatitude = lastKnownLatitude == 0.0 ? null : lastKnownLatitude,
                LastKnownLongitude = lastKnownLongitude == 0.0 ? null : lastKnownLongitude,
                LastKnownRadius = GetOrDefault("LastKnownRadius", "5"),
                GasType = GetOrDefault("GasType", "E5"),
                SortBy = GetOrDefault("SortBy", "Price"),
                OpenNowOnly = GetOrEmpty("OpenNowOnly") == "True"
            };
        }
        catch (Exception)
        {
            // ignore
        }

        return Task.FromResult(settings);
    }

    // Older versions of the writer stored JavaScript nulls verbatim, so
    // localStorage can still hold the literal string "null"; treat it as empty.
    private static string GetOrEmpty(string key)
    {
        var value = JsLocalStorage.Get(key);
        return string.IsNullOrEmpty(value) || value == "null" ? string.Empty : value;
    }

    private static string GetOrDefault(string key, string defaultValue)
    {
        var value = GetOrEmpty(key);
        return value.Length == 0 ? defaultValue : value;
    }
}