using System.Globalization;
using System.Text.Json.Serialization;
using CodiceFiscaleLib.Helpers;

namespace Amichiamoci.App.Models;

/// <summary>Birth details read from an Italian tax code.</summary>
public sealed record DecodedTaxCode(string Value, DateOnly BirthDate, string BirthPlace)
{
    /// <summary>Every name of each town and country, because the library returns only their codes.</summary>
    private static readonly Lazy<ILookup<string, Place>> Places = new(() =>
        new[] { "municipalities.json", "countries.json", "deleted-countries.json" }
            .SelectMany(DataHelper.GetData<List<Place>>)
            .ToLookup(place => place.Code));

    public static DecodedTaxCode? Parse(string? input, DateOnly today)
    {
        Dictionary<string, object> decoded;
        try
        {
            decoded = DecodingHelper.Decode(input ?? "");
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        {
            return null;
        }

        // The library converts local midnight to UTC, which can fall on the previous day.
        var date = DateOnly.FromDateTime(((DateTime)decoded["birthdate"]).ToLocalTime());
        // The code has only two digits for the year, so choose the most recent date that is not in the future.
        if (date > today)
        {
            date = date.AddYears(-100);
        }

        var code = (string)((List<Dictionary<string, object>>)decoded["birthplace"])[0]["code"];
        var names = Places.Value[code];
        var place = names.LastOrDefault(place => place.ExistedOn(date)) ?? names.Last();
        return new((string)decoded["code"], date, place.Name);
    }

    public int AgeOn(DateOnly day)
    {
        var age = day.Year - BirthDate.Year;
        return BirthDate.AddYears(age) > day ? age - 1 : age;
    }

    private sealed record Place(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("date_created")] string Created,
        [property: JsonPropertyName("date_deleted")] string Deleted)
    {
        public bool ExistedOn(DateOnly date)
        {
            var day = date.ToString("yyyy-MM-dd'T00:00:00'", CultureInfo.InvariantCulture);
            return string.CompareOrdinal(Created, day) <= 0
                && (Deleted == "" || string.CompareOrdinal(day, Deleted) <= 0);
        }
    }
}
