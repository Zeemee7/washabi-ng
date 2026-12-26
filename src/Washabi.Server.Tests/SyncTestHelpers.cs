using System.Net.Http.Headers;
using System.Net.Http.Json;
using Washabi.Shared;
using Xunit;

namespace Washabi.Server.Tests;

public static class SyncTestHelpers
{
    // 1x1 transparent PNG.
    public const string PngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl2ZQAAAABJRU5ErkJggg==";

    public static byte[] PngBytes => Convert.FromBase64String(PngBase64);

    public static HttpClient CreateAuthorizedClient(WashabiServerFactory factory, int protocolVersion = WashabiProtocol.Version)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", WashabiServerFactory.ApiKey);
        client.DefaultRequestHeaders.Add(WashabiProtocol.VersionHeader, protocolVersion.ToString());
        return client;
    }

    public static GameUpsertRequest CreateGame(
        string title,
        int? releaseYear = 1993,
        int? criticScore = 90,
        string dateAdded = "2026-03-01T12:00:00Z",
        List<string>? sources = null,
        string? completionStatus = "Played",
        List<string>? categories = null,
        List<StoreLinkDto>? links = null,
        string description = "<p>A great game.</p>",
        bool includeThumbnail = true,
        string? thumbnailVersion = "file:cover.png:123:456",
        int? communityScore = 85)
    {
        return new GameUpsertRequest
        {
            Title = title,
            Description = description,
            ReleaseYear = releaseYear,
            SourceLibraries = sources ?? ["Steam"],
            CriticScore = criticScore,
            CommunityScore = communityScore,
            DateAdded = dateAdded,
            StoreLinks = links ??
            [
                new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/1/" }
            ],
            CompletionStatus = completionStatus,
            Categories = categories ?? ["Action"],
            ThumbnailVersion = thumbnailVersion,
            Thumbnail = includeThumbnail
                ? new ThumbnailDto { ContentType = "image/png", DataBase64 = PngBase64 }
                : null
        };
    }

    public static GameMetadataDto ToMetadata(GameUpsertRequest request)
    {
        return new GameMetadataDto
        {
            Title = request.Title,
            Description = request.Description,
            ReleaseYear = request.ReleaseYear,
            SourceLibraries = request.SourceLibraries,
            CriticScore = request.CriticScore,
            CommunityScore = request.CommunityScore,
            DateAdded = request.DateAdded,
            StoreLinks = request.StoreLinks,
            CompletionStatus = request.CompletionStatus,
            Categories = request.Categories,
            ThumbnailVersion = request.ThumbnailVersion
        };
    }

    public static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string id, GameUpsertRequest request)
    {
        return await client.PutAsJsonAsync($"/api/sync/games/{id}", request);
    }

    public static async Task<ManifestResponse> GetManifestAsync(HttpClient client)
    {
        var manifest = await client.GetFromJsonAsync<ManifestResponse>("/api/sync/manifest");
        Assert.NotNull(manifest);
        return manifest!;
    }
}
