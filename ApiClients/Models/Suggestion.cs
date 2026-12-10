namespace ApiClients.Models;

/// <summary>
/// One geocoding hit. <see cref="Label"/> is the display form used in the
/// suggestion list; <see cref="AddressLine"/> is the short form ("Poststraße 1,
/// 20354 Hamburg") used to fill the search box after an unambiguous result.
/// </summary>
public record Suggestion(string Label, Coords Coords, string? AddressLine = null);
