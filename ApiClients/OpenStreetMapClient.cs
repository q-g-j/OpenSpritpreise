using System;
using System.Collections.Generic;
using System.Linq;
using ApiClients.Models;
using HttpClient;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace ApiClients;

public class OpenStreetMapClient(HttpClientRepository httpClientRepository) : IMapClient
{
    public async Task<Coords?> GetCoordsAsync(Address address, CancellationToken cancellationToken = default)
    {
        Coords? coords = null;
        var url =
            $"https://nominatim.openstreetmap.org/search?q={address.GetUriData()}&format=json&polygon=1&addressdetails=1";

        var result = await httpClientRepository.GetAsync(url, cancellationToken);

        if (string.IsNullOrEmpty(result))
        {
            return null;
        }

        var coordsArray = JsonConvert.DeserializeObject<JArray?>(result);
        if (coordsArray == null || coordsArray.Count == 0)
        {
            return null;
        }

        // JToken.ToString() formats numbers with the current culture, so parse
        // via the numeric cast (same fix as in SuggestAsync, 338a697).
        try
        {
            var lonToken = coordsArray[0]["lon"];
            var latToken = coordsArray[0]["lat"];
            if (lonToken == null || latToken == null)
            {
                return null;
            }

            double lon = (double)lonToken;
            double lat = (double)latToken;
            coords = new Coords(lat, lon);
        }
        catch (Exception)
        {
            // Unexpected shape or non-numeric values: no coordinates.
        }

        return coords;
    }

    public async Task<Address?> GetAddressAsync(Coords coords, CancellationToken cancellationToken = default)
    {
        var url = string.Format(CultureInfo.InvariantCulture,
            "https://nominatim.openstreetmap.org/reverse?lat={0}&lon={1}&format=geocodejson&addressdetails=1",
            coords.Latitude, coords.Longitude);

        var result = await httpClientRepository.GetAsync(url, cancellationToken);

        if (string.IsNullOrEmpty(result))
        {
            return null;
        }

        dynamic? addressObject = JsonConvert.DeserializeObject(result);
        var geoData = addressObject?.features?[0]?.properties?.geocoding;

        string? street = geoData?.street?.ToString();
        string? houseNumber = geoData?.housenumber?.ToString();
        string? postalCode = geoData?.postcode?.ToString();
        string? city = geoData?.city?.ToString();
        string? country = geoData?.country?.ToString();

        if (!string.IsNullOrEmpty(street) && !string.IsNullOrEmpty(houseNumber))
        {
            street += " " + houseNumber;
        }

        return new Address(street, city, postalCode, country);
    }

    // Full-text geocoding via Nominatim search. Used for Enter-to-jump in the
    // location picker and as the typeahead fallback when Photon is unreachable.
    // Nominatim policy: max 1 request/second — callers must throttle.
    public async Task<List<Suggestion>> SearchFullTextAsync(string query, CancellationToken cancellationToken = default)
    {
        var suggestions = new List<Suggestion>();

        if (string.IsNullOrWhiteSpace(query))
        {
            return suggestions;
        }

        var url =
            $"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(query.Trim())}&format=json&limit=6&addressdetails=1";

        var result = await httpClientRepository.GetAsync(url, cancellationToken);
        if (string.IsNullOrEmpty(result))
        {
            return suggestions;
        }

        var results = JsonConvert.DeserializeObject<JArray?>(result);
        if (results == null)
        {
            return suggestions;
        }

        foreach (JToken item in results)
        {
            var lonToken = item["lon"];
            var latToken = item["lat"];
            var label = item["display_name"]?.ToString();

            if (lonToken == null || latToken == null || string.IsNullOrEmpty(label))
            {
                continue;
            }

            // German-only: Nominatim ranks e.g. "Via della Posta" (Vatican)
            // above "Poststraße" for "Poststr."; country_code is authoritative
            // when present. Entries without it are kept (better a rare false
            // positive than dropping a legitimate German hit).
            var countryCode = (item["address"] as JObject)?["country_code"]?.ToString();
            if (!string.IsNullOrEmpty(countryCode) &&
                !string.Equals(countryCode, "de", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                double lon = (double)lonToken;
                double lat = (double)latToken;
                var addressLine = BuildShortAddress(item["address"] as JObject);
                suggestions.Add(new Suggestion(label, new Coords(lat, lon), addressLine));
            }
            catch (Exception)
            {
                // Non-numeric coordinates: skip this entry.
            }
        }

        return DedupByLabel(suggestions);
    }

    // Short address form for the search box ("Poststraße 1, 20354 Hamburg"),
    // same layout as Photon's BuildLabel. Null when Nominatim returned no
    // usable parts — callers then fall back to the full display name.
    private static string? BuildShortAddress(JObject? address)
    {
        if (address == null)
        {
            return null;
        }

        string? road = address["road"]?.ToString();
        string? houseNumber = address["housenumber"]?.ToString();
        string? postalCode = address["postcode"]?.ToString();
        string? city = address["city"]?.ToString();

        var streetLine = road;
        if (!string.IsNullOrEmpty(streetLine) && !string.IsNullOrEmpty(houseNumber))
        {
            streetLine += " " + houseNumber;
        }

        var placeLine = !string.IsNullOrEmpty(postalCode) ? postalCode + " " : string.Empty;
        placeLine += city;

        if (!string.IsNullOrEmpty(streetLine) && !string.IsNullOrEmpty(placeLine.Trim()))
        {
            return streetLine + ", " + placeLine;
        }

        if (!string.IsNullOrEmpty(streetLine))
        {
            return streetLine;
        }

        return string.IsNullOrEmpty(placeLine.Trim()) ? null : placeLine.Trim();
    }

    // Typeahead suggestions via Photon (same OSM data, built for autocomplete).
    // Base URL: parameter > environment variable > public service endpoint.
    private const string DefaultPhotonBaseUrl = "https://photon.komoot.io";
    private const string PhotonUrlEnvVar = "OPENSPRITPREISE_PHOTON_URL";

    public async Task<List<Suggestion>> SuggestAsync(string query, CancellationToken cancellationToken = default, Coords? biasAround = null)
    {
        var suggestions = new List<Suggestion>();

        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
        {
            return suggestions;
        }

        var baseUrl = Environment.GetEnvironmentVariable(PhotonUrlEnvVar);
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = DefaultPhotonBaseUrl;
        }

        // countrycode=DE: the app serves German fuel prices; foreign hits (e.g.
        // "Via della Posta" for "Poststr.") are noise. Location bias prefers
        // results around the current pin (Photon docs: lat/lon + zoom +
        // location_bias_scale; 0.2 weighs proximity over prominence).
        var url =
            $"{baseUrl.TrimEnd('/')}/api/?q={Uri.EscapeDataString(query.Trim())}&limit=6&lang=de&countrycode=DE";
        if (biasAround != null)
        {
            url += string.Format(CultureInfo.InvariantCulture,
                "&lat={0}&lon={1}&zoom=12&location_bias_scale=0.2",
                biasAround.Latitude, biasAround.Longitude);
        }

        var result = await httpClientRepository.GetAsync(url, cancellationToken);
        if (string.IsNullOrEmpty(result))
        {
            return suggestions;
        }

        dynamic? geoJson = JsonConvert.DeserializeObject(result);
        var features = geoJson?.features;
        if (features == null)
        {
            return suggestions;
        }

        foreach (dynamic feature in features)
        {
            var coordinates = feature?.geometry?.coordinates;
            if (coordinates == null) continue;

            // JToken.ToString() formats numbers with the current culture (comma as
            // decimal separator on German systems), so parse via the numeric cast.
            double lon, lat;
            try
            {
                lon = (double)coordinates[0];
                lat = (double)coordinates[1];
            }
            catch (Exception)
            {
                continue;
            }

            var properties = feature?.properties;
            var label = BuildLabel(properties);
            if (label != null)
            {
                // Photon labels are already the short form ("Poststraße 1,
                // 20354 Hamburg") — reuse it as the search-box fill line.
                suggestions.Add(new Suggestion(label, new Coords(lat, lon), label));
            }
        }

        return DedupByLabel(suggestions);
    }

    // Photon (and Nominatim) can return the same address several times under
    // different OSM ids; identical labels would render as duplicate rows in
    // the suggestion list. Keep the best-ranked (first) entry per label.
    private static List<Suggestion> DedupByLabel(List<Suggestion> suggestions)
    {
        return suggestions
            .GroupBy(s => s.Label.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static string? BuildLabel(dynamic? properties)
    {
        if (properties == null) return null;

        string? street = properties.street?.ToString();
        string? houseNumber = properties.housenumber?.ToString();
        string? postalCode = properties.postcode?.ToString();
        string? city = properties.city?.ToString();

        var streetLine = street;
        if (!string.IsNullOrEmpty(streetLine) && !string.IsNullOrEmpty(houseNumber))
        {
            streetLine += " " + houseNumber;
        }

        var placeLine = !string.IsNullOrEmpty(postalCode) ? postalCode + " " : string.Empty;
        placeLine += city;

        if (!string.IsNullOrEmpty(streetLine) && !string.IsNullOrEmpty(placeLine.Trim()))
        {
            return streetLine + ", " + placeLine;
        }

        var name = properties.name?.ToString();
        if (!string.IsNullOrEmpty(name))
        {
            return !string.IsNullOrEmpty(placeLine.Trim()) ? name + ", " + placeLine : name;
        }

        return !string.IsNullOrEmpty(placeLine.Trim()) ? placeLine : null;
    }
}