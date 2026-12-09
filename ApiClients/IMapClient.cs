using ApiClients.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ApiClients;

public interface IMapClient
{
    Task<Coords?> GetCoordsAsync(Address address, CancellationToken cancellationToken = default);
    Task<Address?> GetAddressAsync(Coords coords, CancellationToken cancellationToken = default);
    Task<List<Suggestion>> SuggestAsync(string query, CancellationToken cancellationToken = default);
    Task<List<Suggestion>> SearchFullTextAsync(string query, CancellationToken cancellationToken = default);
}