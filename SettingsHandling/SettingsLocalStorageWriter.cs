using System.Runtime.Versioning;
using System.Threading.Tasks;
using SettingsHandling.Models;
using BrowserInterop;

namespace SettingsHandling;

[SupportedOSPlatform("browser")]
public class SettingsLocalStorageWriter : ISettingsWriter
{
    public Task WriteAsync(Settings? settings)
    {
        if (settings == null) return Task.CompletedTask;

        // Nullable values are marshalled to JavaScript as null, and localStorage
        // stores that as the literal string "null" - map nulls to empty strings
        // so the reader's "?? default" fallbacks work after a reload.
        JsLocalStorage.Set(nameof(settings.TankerkoenigApiKey), settings.TankerkoenigApiKey ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownStreet), settings.LastKnownStreet ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownCity), settings.LastKnownCity ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownPostalCode), settings.LastKnownPostalCode ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownLatitude), settings.LastKnownLatitude?.ToString() ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownLongitude), settings.LastKnownLongitude?.ToString() ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.LastKnownRadius), settings.LastKnownRadius ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.SortBy), settings.SortBy ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.GasType), settings.GasType ?? string.Empty);
        JsLocalStorage.Set(nameof(settings.OpenNowOnly), settings.OpenNowOnly.ToString());

        return Task.CompletedTask;
    }
}