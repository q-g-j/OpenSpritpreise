using System;
using ApiClients.Models;
using HttpClient;
using HttpClient.Exceptions;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using BrowserInterop;

namespace ApiClients;

public class TankerkönigClient(HttpClientRepository httpClientRepository) : IOpenSpritpreiseClient
{
    public async Task<List<Station>?> GetStationsAsync(string apiKey, Coords coords, int radius,
        CancellationToken cancellationToken = default)
    {
        // time (unix seconds) makes Tankerkönig evaluate isOpen for the current moment.
        var url = string.Format(CultureInfo.InvariantCulture,
            "https://creativecommons.tankerkoenig.de/json/list.php?lat={0}&lng={1}&rad={2}&type=all&time={3}&apikey={4}",
            coords.Latitude, coords.Longitude, radius,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds(), apiKey);

        string result;

        if (OperatingSystem.IsBrowser())
        {
            result = await JsWebApiClient.GetAsync(url);
        }
        else
        {
            result = await httpClientRepository.GetAsync(url, cancellationToken);
        }

        if (string.IsNullOrEmpty(result))
        {
            return null;
        }

        dynamic? jsonObject = JsonConvert.DeserializeObject(result);

        if (jsonObject == null) return null;

        // Tankerkönig signals rejections (invalid key, rate limit) with ok:false
        // plus an error message instead of a stations list — surface the reason
        // instead of pretending the area simply has no stations. (The null-state
        // of the dynamic root can't be tracked by the compiler; it was checked
        // above.)
        dynamic? okToken = jsonObject!.ok;
        if (okToken != null && !okToken.ToBool())
        {
            var errorMessage = jsonObject!.error?.message?.ToString() ?? "Unbekannter Fehler";
            throw new HttpClientException("Tankerkönig-API: " + errorMessage);
        }

        if (jsonObject!.stations == null) return null;

        var stations = new List<Station>();
        var stationsObject = JsonConvert.DeserializeObject<List<dynamic>>(jsonObject?.stations.ToString());
        foreach (var station in stationsObject)
        {
            var stationModel = new Station
            {
                Name = station.name,
                Brand = station.brand,
                Distance = station.dist,
                Street = station.street,
                HouseNumber = station.houseNumber,
                City = station.place,
                IsOpen = station.isOpen,
                PostalCode = station.postCode,
                E5 = station.e5,
                E10 = station.e10,
                Diesel = station.diesel
            };

            stations.Add(stationModel);
        }

        return stations;
    }
}