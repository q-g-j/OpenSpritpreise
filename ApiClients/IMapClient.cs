using ApiClients.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ApiClients;

public interface IMapClient
{
    Task<Coords?> GetCoordsAsync(Address address, CancellationToken cancellationToken = default);
    Task<Address?> GetAddressAsync(Coords coords, CancellationToken cancellationToken = default);

    /// <summary>
    /// Typeahead suggestions. <paramref name="biasAround"/> prefers results
    /// near that point (Photon location bias, city-scale radius).
    /// </summary>
    Task<List<Suggestion>> SuggestAsync(string query, CancellationToken cancellationToken = default, Coords? biasAround = null);
    Task<List<Suggestion>> SearchFullTextAsync(string query, CancellationToken cancellationToken = default);
}