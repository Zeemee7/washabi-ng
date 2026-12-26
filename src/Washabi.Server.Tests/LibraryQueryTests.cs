using Microsoft.AspNetCore.Http;
using Washabi.Shared;
using Xunit;

namespace Washabi.Server.Tests;

public sealed class LibraryQueryTests
{
    private static readonly List<GameRecord> Games =
    [
        new GameRecord
        {
            Id = "a",
            Title = "Command & Conquer",
            Description = "RTS",
            ReleaseYear = 1995,
            CriticScore = 90,
            CommunityScore = 91,
            DateAdded = "2026-03-01T12:00:00.0000000Z",
            CompletionStatus = "Played",
            SourceLibraries = ["Steam", "GOG"],
            Categories = ["Strategy", "RTS"],
            StoreLinks =
            [
                new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2229/" },
                new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/command_and_conquer" }
            ]
        },
        new GameRecord
        {
            Id = "b",
            Title = "The Witcher 3",
            Description = "RPG",
            ReleaseYear = 2015,
            CriticScore = 93,
            CommunityScore = 96,
            DateAdded = "2026-02-01T12:00:00.0000000Z",
            CompletionStatus = "Beaten",
            SourceLibraries = ["GOG"],
            Categories = ["RPG"],
            StoreLinks = [new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/witcher3" }]
        },
        new GameRecord
        {
            Id = "c",
            Title = "Doom",
            Description = "Shooter",
            ReleaseYear = 1993,
            CriticScore = 87,
            CommunityScore = 90,
            DateAdded = "2026-01-01T12:00:00.0000000Z",
            CompletionStatus = "Playing",
            SourceLibraries = ["Steam"],
            Categories = ["Action"],
            StoreLinks = [new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2280/" }]
        },
        new GameRecord
        {
            Id = "d",
            Title = "Mystery Game",
            Description = "",
            ReleaseYear = null,
            CriticScore = null,
            CommunityScore = null,
            DateAdded = null,
            CompletionStatus = null,
            SourceLibraries = ["Epic"],
            Categories = [],
            StoreLinks = []
        }
    ];

    private static List<string> Ids(GameQuery query)
    {
        var (items, _) = LibraryQueryService.Query(Games, query);
        return items.Select(item => item.Id).ToList();
    }

    [Fact]
    public void DefaultSortIsDateAddedDescending_WithNullsLast()
    {
        Assert.Equal(["a", "b", "c", "d"], Ids(new GameQuery()));
    }

    [Fact]
    public void SortsByTitleReleaseYearCriticScoreCommunityScoreAndDateAdded()
    {
        Assert.Equal(["a", "c", "d", "b"], Ids(new GameQuery { Sort = "title", Order = "asc" }));
        Assert.Equal(["b", "a", "c", "d"], Ids(new GameQuery { Sort = "releaseYear", Order = "desc" }));
        Assert.Equal(["c", "a", "b", "d"], Ids(new GameQuery { Sort = "releaseYear", Order = "asc" }));
        Assert.Equal(["b", "a", "c", "d"], Ids(new GameQuery { Sort = "criticScore", Order = "desc" }));
        Assert.Equal(["c", "a", "b", "d"], Ids(new GameQuery { Sort = "criticScore", Order = "asc" }));
        Assert.Equal(["b", "a", "c", "d"], Ids(new GameQuery { Sort = "communityScore", Order = "desc" }));
        Assert.Equal(["c", "a", "b", "d"], Ids(new GameQuery { Sort = "communityScore", Order = "asc" }));
        Assert.Equal(["c", "b", "a", "d"], Ids(new GameQuery { Sort = "dateAdded", Order = "asc" }));
    }

    [Fact]
    public void SearchMatchesTitleWithStopWordRules()
    {
        Assert.Equal(["a"], Ids(new GameQuery { Q = "command and CONQUER" }));
        Assert.Equal(["b"], Ids(new GameQuery { Q = "\"the witcher\"" }));
        Assert.Equal(["b"], Ids(new GameQuery { Q = "witcher" }));
    }

    [Fact]
    public void FiltersByAllListMetadataFields()
    {
        Assert.Equal(["a", "c"], Ids(new GameQuery { Sources = ["Steam"] }));
        Assert.Equal(["a", "c", "d"], Ids(new GameQuery { Sources = ["steam", "epic"] }));
        Assert.Equal(["b"], Ids(new GameQuery { Categories = ["RPG"] }));
        Assert.Equal(["a", "b"], Ids(new GameQuery { Statuses = ["Played", "Beaten"] }));
        Assert.Equal(["a"], Ids(new GameQuery { YearFrom = 1994, YearTo = 2000 }));
        Assert.Equal(["a", "b"], Ids(new GameQuery { ScoreFrom = 88 }));
        Assert.Equal(["c"], Ids(new GameQuery { ScoreTo = 88 }));
        Assert.Equal(["a", "b"], Ids(new GameQuery { CommunityScoreFrom = 91 }));
        Assert.Equal(["c"], Ids(new GameQuery { CommunityScoreTo = 90 }));
        Assert.Equal(["b"], Ids(new GameQuery
        {
            AddedFrom = DateTimeOffset.Parse("2026-02-01T00:00:00Z"),
            AddedToExclusive = DateTimeOffset.Parse("2026-02-02T00:00:00Z")
        }));
        Assert.Equal(["b"], Ids(new GameQuery
        {
            Sources = ["GOG"],
            Categories = ["RPG"],
            Statuses = ["Beaten"]
        }));
    }

    [Fact]
    public void PaginatesResults()
    {
        var (firstPage, total) = LibraryQueryService.Query(Games, new GameQuery { Page = 1, PageSize = 2 });
        Assert.Equal(4, total);
        Assert.Equal(["a", "b"], firstPage.Select(item => item.Id).ToList());

        var (secondPage, _) = LibraryQueryService.Query(Games, new GameQuery { Page = 2, PageSize = 2 });
        Assert.Equal(["c", "d"], secondPage.Select(item => item.Id).ToList());
    }

    [Fact]
    public void BuildsFacetsFromAllGames()
    {
        var facets = LibraryQueryService.BuildFacets(Games);
        Assert.Equal(["Epic", "GOG", "Steam"], facets.Sources);
        Assert.Equal(["Action", "RPG", "RTS", "Strategy"], facets.Categories);
        Assert.Equal(["Beaten", "Played", "Playing"], facets.Statuses);
        Assert.Equal(1993, facets.ReleaseYearMin);
        Assert.Equal(2015, facets.ReleaseYearMax);
        Assert.Equal(87, facets.CriticScoreMin);
        Assert.Equal(93, facets.CriticScoreMax);
        Assert.Equal(90, facets.CommunityScoreMin);
        Assert.Equal(96, facets.CommunityScoreMax);
        Assert.Equal("2026-01-01", facets.DateAddedMin);
        Assert.Equal("2026-03-01", facets.DateAddedMax);
    }

    [Fact]
    public void QueryParsingRejectsInvalidParameters()
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?sort=unknown");
        Assert.False(GameQuery.TryParse(context.Request, out _, out var error));
        Assert.Contains("sort", error, StringComparison.OrdinalIgnoreCase);

        context.Request.QueryString = new QueryString("?yearFrom=2000&yearTo=1990");
        Assert.False(GameQuery.TryParse(context.Request, out _, out _));

        context.Request.QueryString = new QueryString("?pageSize=500");
        Assert.False(GameQuery.TryParse(context.Request, out _, out _));

        context.Request.QueryString = new QueryString("?addedFrom=2026-13-99");
        Assert.False(GameQuery.TryParse(context.Request, out _, out _));

        context.Request.QueryString = new QueryString("?sort=communityScore&order=desc&communityScoreFrom=80&communityScoreTo=95");
        Assert.True(GameQuery.TryParse(context.Request, out var parsed, out _));
        Assert.Equal("communityScore", parsed.Sort);
        Assert.Equal(80, parsed.CommunityScoreFrom);
        Assert.Equal(95, parsed.CommunityScoreTo);
    }

    [Fact]
    public void Overview_IncludesCompletionStatusAndCommunityScore()
    {
        var (items, _) = LibraryQueryService.Query(Games, new GameQuery { Sort = "title", Order = "asc" });
        var commandAndConquer = items.First();
        Assert.Equal("Played", commandAndConquer.CompletionStatus);
        Assert.Equal(91, commandAndConquer.CommunityScore);
    }

    [Fact]
    public void HandlesFiveThousandGamesQuickly()
    {
        var games = new List<GameRecord>(5000);
        for (var index = 0; index < 5000; index++)
        {
            games.Add(new GameRecord
            {
                Id = index.ToString("D5"),
                Title = index % 10 == 0 ? $"Command & Conquer {index}" : $"Game {index}",
                Description = "",
                ReleaseYear = 1990 + index % 35,
                CriticScore = index % 101,
                CommunityScore = (index * 7) % 101,
                DateAdded = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero)
                    .AddMinutes(index)
                    .ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'"),
                CompletionStatus = "Played",
                SourceLibraries = ["Steam"],
                Categories = ["Action"]
            });
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var (items, total) = LibraryQueryService.Query(
            games,
            new GameQuery { Q = "command and conquer", Sort = "communityScore", Order = "desc", Page = 1, PageSize = 60 });
        stopwatch.Stop();

        Assert.Equal(60, items.Count);
        Assert.Equal(500, total);
        Assert.True(stopwatch.ElapsedMilliseconds < 1000, $"Query took {stopwatch.ElapsedMilliseconds} ms");
    }
}
