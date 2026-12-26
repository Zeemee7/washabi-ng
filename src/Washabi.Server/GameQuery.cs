using System.Globalization;
using Washabi.Shared;

namespace Washabi.Server;

public sealed class GameQuery
{
    public string? Q { get; init; }
    public string Sort { get; init; } = "dateAdded";
    public string Order { get; init; } = "desc";
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 60;
    public List<string> Sources { get; init; } = [];
    public List<string> Categories { get; init; } = [];
    public List<string> Statuses { get; init; } = [];
    public int? YearFrom { get; init; }
    public int? YearTo { get; init; }
    public int? ScoreFrom { get; init; }
    public int? ScoreTo { get; init; }
    public int? CommunityScoreFrom { get; init; }
    public int? CommunityScoreTo { get; init; }
    public DateTimeOffset? AddedFrom { get; init; }
    public DateTimeOffset? AddedToExclusive { get; init; }

    public static bool TryParse(HttpRequest request, out GameQuery query, out string? error)
    {
        var values = request.Query;
        var sortRaw = values["sort"].ToString();
        var sort = string.IsNullOrWhiteSpace(sortRaw) ? "dateAdded" : sortRaw.Trim();
        sort = sort.ToLowerInvariant() switch
        {
            "title" => "title",
            "releaseyear" => "releaseYear",
            "criticscore" => "criticScore",
            "communityscore" => "communityScore",
            "dateadded" => "dateAdded",
            _ => string.Empty
        };
        if (sort.Length == 0)
        {
            query = new GameQuery();
            error = "Invalid sort. Allowed values: title, releaseYear, criticScore, communityScore, dateAdded.";
            return false;
        }

        var orderRaw = values["order"].ToString();
        var order = string.IsNullOrWhiteSpace(orderRaw)
            ? (sort == "dateAdded" ? "desc" : "asc")
            : orderRaw.Trim().ToLowerInvariant();
        if (order != "asc" && order != "desc")
        {
            query = new GameQuery();
            error = "Invalid order. Allowed values: asc, desc.";
            return false;
        }

        if (!TryParsePositiveInt(values["page"].ToString(), 1, out var page) ||
            !TryParsePositiveInt(values["pageSize"].ToString(), 60, out var pageSize) ||
            pageSize > 120)
        {
            query = new GameQuery();
            error = "Invalid pagination. page must be >= 1 and pageSize must be between 1 and 120.";
            return false;
        }

        if (!TryParseOptionalInt(values["yearFrom"].ToString(), out var yearFrom, out var yearFromValid) ||
            !TryParseOptionalInt(values["yearTo"].ToString(), out var yearTo, out var yearToValid) ||
            !TryParseOptionalInt(values["scoreFrom"].ToString(), out var scoreFrom, out var scoreFromValid) ||
            !TryParseOptionalInt(values["scoreTo"].ToString(), out var scoreTo, out var scoreToValid) ||
            !TryParseOptionalInt(values["communityScoreFrom"].ToString(), out var communityScoreFrom, out var communityFromValid) ||
            !TryParseOptionalInt(values["communityScoreTo"].ToString(), out var communityScoreTo, out var communityToValid) ||
            !yearFromValid || !yearToValid || !scoreFromValid || !scoreToValid ||
            !communityFromValid || !communityToValid)
        {
            query = new GameQuery();
            error = "Invalid numeric range filter.";
            return false;
        }

        if ((yearFrom.HasValue && yearTo.HasValue && yearFrom > yearTo) ||
            (scoreFrom.HasValue && scoreTo.HasValue && scoreFrom > scoreTo) ||
            (communityScoreFrom.HasValue && communityScoreTo.HasValue && communityScoreFrom > communityScoreTo))
        {
            query = new GameQuery();
            error = "Range filter start must not be greater than range filter end.";
            return false;
        }

        if (!TryParseOptionalDate(values["addedFrom"].ToString(), out var addedFrom, out var addedFromValid) ||
            !TryParseOptionalDate(values["addedTo"].ToString(), out var addedTo, out var addedToValid) ||
            !addedFromValid || !addedToValid ||
            (addedFrom.HasValue && addedTo.HasValue && addedFrom > addedTo))
        {
            query = new GameQuery();
            error = "Invalid date added range filter. Use YYYY-MM-DD.";
            return false;
        }

        query = new GameQuery
        {
            Q = values["q"].ToString(),
            Sort = sort,
            Order = order,
            Page = page,
            PageSize = pageSize,
            Sources = ReadMultiValue(values["source"]),
            Categories = ReadMultiValue(values["category"]),
            Statuses = ReadMultiValue(values["status"]),
            YearFrom = yearFrom,
            YearTo = yearTo,
            ScoreFrom = scoreFrom,
            ScoreTo = scoreTo,
            CommunityScoreFrom = communityScoreFrom,
            CommunityScoreTo = communityScoreTo,
            AddedFrom = addedFrom,
            AddedToExclusive = addedTo?.ToUniversalTime().AddDays(1)
        };
        error = null;
        return true;
    }

    private static List<string> ReadMultiValue(Microsoft.Extensions.Primitives.StringValues values)
    {
        return values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool TryParsePositiveInt(string? value, int defaultValue, out int result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = defaultValue;
            return true;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) && result >= 1;
    }

    private static bool TryParseOptionalInt(string? value, out int? result, out bool valid)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = null;
            valid = true;
            return true;
        }

        valid = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed);
        result = valid ? parsed : null;
        return valid;
    }

    private static bool TryParseOptionalDate(string? value, out DateTimeOffset? result, out bool valid)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = null;
            valid = true;
            return true;
        }

        valid = DateTimeOffset.TryParseExact(
            value,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed);
        result = valid ? parsed : null;
        return valid;
    }
}
