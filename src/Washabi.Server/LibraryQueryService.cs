using System.Globalization;
using Washabi.Shared;

namespace Washabi.Server;

public sealed class LibraryQueryService
{
    public static (List<GameOverviewDto> Items, int Total) Query(
        IReadOnlyList<GameRecord> games,
        GameQuery query)
    {
        var filtered = games.Where(game => Matches(game, query));
        var ordered = ApplySort(filtered, query.Sort, query.Order);
        var total = ordered.Count();
        var items = ordered
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(ToOverview)
            .ToList();
        return (items, total);
    }

    public static GameDetailDto ToDetail(GameRecord game)
    {
        return new GameDetailDto
        {
            Id = game.Id,
            Title = game.Title,
            Description = game.Description,
            ThumbnailUrl = game.ThumbnailUrl,
            ReleaseYear = game.ReleaseYear,
            CriticScore = game.CriticScore,
            DateAdded = game.DateAdded,
            SourceLibraries = [.. game.SourceLibraries],
            StoreLinks = game.StoreLinks
                .Select(link => new StoreLinkDto { Name = link.Name, Url = link.Url })
                .ToList(),
            CompletionStatus = game.CompletionStatus,
            Categories = [.. game.Categories],
            IsExample = game.IsExample
        };
    }

    public static GameOverviewDto ToOverview(GameRecord game)
    {
        return new GameOverviewDto
        {
            Id = game.Id,
            Title = game.Title,
            ThumbnailUrl = game.ThumbnailUrl,
            ReleaseYear = game.ReleaseYear,
            CriticScore = game.CriticScore,
            SourceLibraries = [.. game.SourceLibraries],
            IsExample = game.IsExample
        };
    }

    public static FacetsResponse BuildFacets(IReadOnlyList<GameRecord> games)
    {
        var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var statuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var storeLinks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var years = new List<int>();
        var scores = new List<int>();
        var dates = new List<DateTimeOffset>();

        foreach (var game in games)
        {
            foreach (var source in game.SourceLibraries)
            {
                if (!string.IsNullOrWhiteSpace(source))
                {
                    sources.Add(source);
                }
            }

            foreach (var category in game.Categories)
            {
                if (!string.IsNullOrWhiteSpace(category))
                {
                    categories.Add(category);
                }
            }

            if (!string.IsNullOrWhiteSpace(game.CompletionStatus))
            {
                statuses.Add(game.CompletionStatus);
            }

            foreach (var link in game.StoreLinks)
            {
                var name = EffectiveLinkName(link);
                if (!string.IsNullOrWhiteSpace(name))
                {
                    storeLinks.Add(name);
                }
            }

            if (game.ReleaseYear.HasValue)
            {
                years.Add(game.ReleaseYear.Value);
            }

            if (game.CriticScore.HasValue)
            {
                scores.Add(game.CriticScore.Value);
            }

            if (TryParseDate(game.DateAdded, out var date))
            {
                dates.Add(date);
            }
        }

        return new FacetsResponse
        {
            Sources = SortNames(sources),
            Categories = SortNames(categories),
            Statuses = SortNames(statuses),
            StoreLinks = SortNames(storeLinks),
            ReleaseYearMin = years.Count == 0 ? null : years.Min(),
            ReleaseYearMax = years.Count == 0 ? null : years.Max(),
            CriticScoreMin = scores.Count == 0 ? null : scores.Min(),
            CriticScoreMax = scores.Count == 0 ? null : scores.Max(),
            DateAddedMin = dates.Count == 0 ? null : dates.Min().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateAddedMax = dates.Count == 0 ? null : dates.Max().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }

    private static List<string> SortNames(IEnumerable<string> names)
    {
        return names
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    private static bool Matches(GameRecord game, GameQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Q) && !SearchText.Matches(game.Title, query.Q))
        {
            return false;
        }

        if (query.Sources.Count > 0 && !ContainsAny(game.SourceLibraries, query.Sources))
        {
            return false;
        }

        if (query.Categories.Count > 0 && !ContainsAny(game.Categories, query.Categories))
        {
            return false;
        }

        if (query.Statuses.Count > 0 &&
            (string.IsNullOrWhiteSpace(game.CompletionStatus) ||
             !query.Statuses.Contains(game.CompletionStatus, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (query.Links.Count > 0)
        {
            var linkMatches = game.StoreLinks.Any(link =>
                query.Links.Any(filter =>
                    string.Equals(link.Name, filter, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(EffectiveLinkName(link), filter, StringComparison.OrdinalIgnoreCase) ||
                    (Uri.TryCreate(link.Url, UriKind.Absolute, out var uri) &&
                     string.Equals(uri.Host, filter, StringComparison.OrdinalIgnoreCase))));
            if (!linkMatches)
            {
                return false;
            }
        }

        if (query.YearFrom.HasValue || query.YearTo.HasValue)
        {
            if (!game.ReleaseYear.HasValue)
            {
                return false;
            }

            if (query.YearFrom.HasValue && game.ReleaseYear < query.YearFrom)
            {
                return false;
            }

            if (query.YearTo.HasValue && game.ReleaseYear > query.YearTo)
            {
                return false;
            }
        }

        if (query.ScoreFrom.HasValue || query.ScoreTo.HasValue)
        {
            if (!game.CriticScore.HasValue)
            {
                return false;
            }

            if (query.ScoreFrom.HasValue && game.CriticScore < query.ScoreFrom)
            {
                return false;
            }

            if (query.ScoreTo.HasValue && game.CriticScore > query.ScoreTo)
            {
                return false;
            }
        }

        if (query.AddedFrom.HasValue || query.AddedToExclusive.HasValue)
        {
            if (!TryParseDate(game.DateAdded, out var added))
            {
                return false;
            }

            if (query.AddedFrom.HasValue && added < query.AddedFrom.Value)
            {
                return false;
            }

            if (query.AddedToExclusive.HasValue && added >= query.AddedToExclusive.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsAny(IEnumerable<string> values, List<string> filters)
    {
        return values.Any(value => filters.Contains(value, StringComparer.OrdinalIgnoreCase));
    }

    private static string EffectiveLinkName(StoreLinkDto link)
    {
        if (!string.IsNullOrWhiteSpace(link.Name))
        {
            return link.Name;
        }

        if (Uri.TryCreate(link.Url, UriKind.Absolute, out var uri))
        {
            return uri.Host;
        }

        return link.Url;
    }

    private static bool TryParseDate(string? value, out DateTimeOffset result)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            result = default;
            return false;
        }

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out result);
    }

    private static IEnumerable<GameRecord> ApplySort(IEnumerable<GameRecord> games, string sort, string order)
    {
        var ascending = order == "asc";
        return sort switch
        {
            "title" => ascending
                ? games.OrderBy(game => game.Title, StringComparer.OrdinalIgnoreCase).ThenBy(game => game.Id, StringComparer.Ordinal)
                : games.OrderByDescending(game => game.Title, StringComparer.OrdinalIgnoreCase).ThenByDescending(game => game.Id, StringComparer.Ordinal),
            "releaseYear" => SortNullableInt(games, game => game.ReleaseYear, ascending),
            "criticScore" => SortNullableInt(games, game => game.CriticScore, ascending),
            _ => SortNullableString(games, game => game.DateAdded, ascending)
        };
    }

    private static IEnumerable<GameRecord> SortNullableInt(IEnumerable<GameRecord> games, Func<GameRecord, int?> selector, bool ascending)
    {
        var withNullsLast = games.OrderBy(game => selector(game).HasValue ? 0 : 1);
        var tieBreaker = ascending
            ? withNullsLast.ThenBy(game => selector(game) ?? 0).ThenBy(game => game.Id, StringComparer.Ordinal)
            : withNullsLast.ThenByDescending(game => selector(game) ?? 0).ThenBy(game => game.Id, StringComparer.Ordinal);
        return tieBreaker;
    }

    private static IEnumerable<GameRecord> SortNullableString(IEnumerable<GameRecord> games, Func<GameRecord, string?> selector, bool ascending)
    {
        var withNullsLast = games.OrderBy(game => string.IsNullOrWhiteSpace(selector(game)) ? 1 : 0);
        var tieBreaker = ascending
            ? withNullsLast.ThenBy(game => selector(game) ?? string.Empty, StringComparer.Ordinal).ThenBy(game => game.Id, StringComparer.Ordinal)
            : withNullsLast.ThenByDescending(game => selector(game) ?? string.Empty, StringComparer.Ordinal).ThenBy(game => game.Id, StringComparer.Ordinal);
        return tieBreaker;
    }
}
