using System.Net;
using System.Text;
using Washabi.Shared;
using Xunit;

namespace Washabi.Plugin.Core.Tests;

public sealed class HttpWashabiSyncApiTests
{
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string, HttpResponseMessage> _responder;
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        public StubHandler(Func<HttpRequestMessage, string, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return _responder(request, LastBody ?? string.Empty);
        }
    }

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    [Fact]
    public async Task UploadGame_SendsCamelCaseJsonWithInheritedFieldsAndAuthHeaders()
    {
        var handler = new StubHandler((_, _) => JsonResponse("{\"id\":\"test\",\"hash\":\"abc\"}"));
        using var httpClient = new HttpClient(handler);
        using var api = new HttpWashabiSyncApi("https://games.example.test/base/", "secret-key", httpClient);

        var request = new GameUpsertRequest
        {
            Title = "Command & Conquer",
            Description = "<p>RTS</p>",
            ReleaseYear = 1995,
            SourceLibraries = ["Steam", "GOG"],
            CriticScore = 90,
            CommunityScore = 87,
            DateAdded = "2026-03-01T12:00:00.0000000Z",
            StoreLinks = [new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/cnc" }],
            CompletionStatus = "Played",
            Categories = ["Strategy"],
            ThumbnailVersion = "file:cover.png:1:2",
            Thumbnail = new ThumbnailDto { ContentType = "image/png", DataBase64 = "AAAA" }
        };

        await api.UploadGameAsync("00000000-0000-0000-0000-000000000001", request, CancellationToken.None);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Put, handler.LastRequest!.Method);
        Assert.Equal("https://games.example.test/base/api/sync/games/00000000-0000-0000-0000-000000000001", handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization!.Scheme);
        Assert.Equal("secret-key", handler.LastRequest.Headers.Authorization.Parameter);
        Assert.Equal(WashabiProtocol.Version.ToString(), handler.LastRequest.Headers.GetValues(WashabiProtocol.VersionHeader).Single());

        using var document = System.Text.Json.JsonDocument.Parse(handler.LastBody!);
        var root = document.RootElement;
        Assert.Equal("Command & Conquer", root.GetProperty("title").GetString());
        Assert.Equal("<p>RTS</p>", root.GetProperty("description").GetString());
        Assert.Equal(1995, root.GetProperty("releaseYear").GetInt32());
        Assert.Equal(90, root.GetProperty("criticScore").GetInt32());
        Assert.Equal(87, root.GetProperty("communityScore").GetInt32());
        Assert.Equal("file:cover.png:1:2", root.GetProperty("thumbnailVersion").GetString());
        Assert.Equal("Played", root.GetProperty("completionStatus").GetString());
        Assert.Equal(["Steam", "GOG"], root.GetProperty("sourceLibraries").EnumerateArray().Select(e => e.GetString()!).ToArray());
        var thumbnail = root.GetProperty("thumbnail");
        Assert.Equal("image/png", thumbnail.GetProperty("contentType").GetString());
        Assert.Equal("AAAA", thumbnail.GetProperty("dataBase64").GetString());
    }

    [Fact]
    public async Task ManifestAndCompatibility_AreDeserializedFromCamelCaseResponses()
    {
        var handler = new StubHandler((request, _) =>
            request.RequestUri!.AbsolutePath.EndsWith("/compatibility", StringComparison.Ordinal)
                ? JsonResponse($"{{\"protocolVersion\":{WashabiProtocol.Version},\"serverVersion\":\"20261218.230055.0.0\"}}")
                : JsonResponse($"{{\"protocolVersion\":{WashabiProtocol.Version},\"serverVersion\":\"20261218.230055.0.0\",\"games\":[{{\"id\":\"abc\",\"hash\":\"deadbeef\"}}]}}"));
        using var httpClient = new HttpClient(handler);
        using var api = new HttpWashabiSyncApi("https://games.example.test", "key", httpClient);

        var compatibility = await api.CheckCompatibilityAsync(CancellationToken.None);
        Assert.Equal(WashabiProtocol.Version, compatibility.ProtocolVersion);
        Assert.Equal("20261218.230055.0.0", compatibility.ServerVersion);

        var manifest = await api.GetManifestAsync(CancellationToken.None);
        Assert.Equal(WashabiProtocol.Version, manifest.ProtocolVersion);
        Assert.Single(manifest.Games);
        Assert.Equal("abc", manifest.Games[0].Id);
        Assert.Equal("deadbeef", manifest.Games[0].Hash);
    }

    [Fact]
    public async Task MapsAuthenticationAndProtocolErrors()
    {
        using (var api = new HttpWashabiSyncApi("https://games.example.test", "bad", new HttpClient(new StubHandler((_, _) => JsonResponse("{\"error\":\"Unauthorized.\"}", HttpStatusCode.Unauthorized)))))
        {
            await Assert.ThrowsAsync<WashabiAuthenticationException>(() => api.GetManifestAsync(CancellationToken.None));
        }

        using (var api = new HttpWashabiSyncApi("https://games.example.test", "key", new HttpClient(new StubHandler((_, _) =>
                   JsonResponse("{\"error\":\"Incompatible\",\"protocolVersion\":999,\"serverVersion\":\"future\"}", (HttpStatusCode)426)))))
        {
            var exception = await Assert.ThrowsAsync<WashabiIncompatibleException>(() => api.GetManifestAsync(CancellationToken.None));
            Assert.Equal(999, exception.ServerProtocolVersion);
            Assert.Equal("future", exception.ServerVersion);
        }

        using (var api = new HttpWashabiSyncApi("https://games.example.test", "key", new HttpClient(new StubHandler((_, _) =>
                   JsonResponse("{\"protocolVersion\":999,\"serverVersion\":\"future\"}")))))
        {
            await Assert.ThrowsAsync<WashabiIncompatibleException>(() => api.CheckCompatibilityAsync(CancellationToken.None));
        }
    }
}
