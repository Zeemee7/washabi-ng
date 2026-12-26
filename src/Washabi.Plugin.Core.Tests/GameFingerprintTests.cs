using Washabi.Shared;
using Xunit;

namespace Washabi.Plugin.Core.Tests;

public sealed class GameFingerprintTests
{
    private static GameMetadataDto BaseMetadata() => new()
    {
        Title = "Command & Conquer",
        Description = "<p>RTS</p>",
        ReleaseYear = 1995,
        CriticScore = 90,
        CommunityScore = 92,
        DateAdded = "2026-03-01T12:00:00Z",
        CompletionStatus = "Played",
        SourceLibraries = ["Steam", "GOG"],
        Categories = ["Strategy", "RTS"],
        StoreLinks =
        [
            new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2229/" },
            new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/command_and_conquer" }
        ],
        ThumbnailVersion = "file:cover.png:123:456"
    };

    [Fact]
    public void Fingerprint_IsStableRegardlessOfListOrderAndDateFormat()
    {
        var first = BaseMetadata();
        var second = BaseMetadata();
        second.SourceLibraries = ["GOG", "Steam", "Steam"];
        second.Categories = ["RTS", "Strategy"];
        second.StoreLinks = second.StoreLinks.AsEnumerable().Reverse().ToList();
        second.DateAdded = "2026-03-01T12:00:00.0000000Z";

        Assert.Equal(GameFingerprint.Compute(first), GameFingerprint.Compute(second));
        Assert.Equal(64, GameFingerprint.Compute(first).Length);
    }

    [Theory]
    [InlineData("title")]
    [InlineData("description")]
    [InlineData("releaseYear")]
    [InlineData("sources")]
    [InlineData("criticScore")]
    [InlineData("communityScore")]
    [InlineData("dateAdded")]
    [InlineData("links")]
    [InlineData("status")]
    [InlineData("categories")]
    [InlineData("thumbnailVersion")]
    public void Fingerprint_ChangesWhenAnyMetadataFieldChanges(string field)
    {
        var original = BaseMetadata();
        var changed = BaseMetadata();
        switch (field)
        {
            case "title": changed.Title = "Other"; break;
            case "description": changed.Description = "Other"; break;
            case "releaseYear": changed.ReleaseYear = 1996; break;
            case "sources": changed.SourceLibraries = ["Steam"]; break;
            case "criticScore": changed.CriticScore = 91; break;
            case "communityScore": changed.CommunityScore = 93; break;
            case "dateAdded": changed.DateAdded = "2026-03-02T12:00:00Z"; break;
            case "links": changed.StoreLinks = [new StoreLinkDto { Name = "Steam", Url = "https://other" }]; break;
            case "status": changed.CompletionStatus = "Beaten"; break;
            case "categories": changed.Categories = ["Strategy"]; break;
            case "thumbnailVersion": changed.ThumbnailVersion = "file:cover.png:999:456"; break;
        }

        Assert.NotEqual(GameFingerprint.Compute(original), GameFingerprint.Compute(changed));
    }

    [Theory]
    [InlineData("Steam", "https://store.steampowered.com/app/1", "Steam", "https://store.steampowered.com/app/1")]
    [InlineData(" GOG ", "  https://www.gog.com/game/doom  ", "GOG", "https://www.gog.com/game/doom")]
    [InlineData("GOG", "http://www.gog.com/game/doom", "GOG", "http://www.gog.com/game/doom")]
    [InlineData("GOG", "www.gog.com/game/doom", "GOG", "https://www.gog.com/game/doom")]
    [InlineData("Store", "example.com/path", "Store", "https://example.com/path")]
    public void StoreLinkNormalizer_AcceptsAndTrimsValidWebLinks(string name, string url, string expectedName, string expectedUrl)
    {
        Assert.True(StoreLinkNormalizer.TryNormalize(name, url, out var link));
        Assert.Equal(expectedName, link.Name);
        Assert.Equal(expectedUrl, link.Url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("javascript:alert(1)")]
    [InlineData("steam://run/123")]
    [InlineData("mailto:test@example.com")]
    [InlineData("not a url")]
    [InlineData("localhost:8080")]
    [InlineData("https://")]
    public void StoreLinkNormalizer_RejectsUnsafeOrInvalidLinks(string url)
    {
        Assert.False(StoreLinkNormalizer.TryNormalize("Store", url, out var link));
        Assert.Null(link);
    }

    [Fact]
    public void Normalizer_SortsListsAndDeduplicates()
    {
        var normalized = GameMetadataNormalizer.Normalize(BaseMetadata());
        Assert.Equal(["GOG", "Steam"], normalized.SourceLibraries);
        Assert.Equal(["RTS", "Strategy"], normalized.Categories);
        Assert.Equal("GOG", normalized.StoreLinks[0].Name);
        Assert.Equal("Steam", normalized.StoreLinks[1].Name);
        Assert.Equal("2026-03-01T12:00:00.0000000Z", normalized.DateAdded);
    }
}
