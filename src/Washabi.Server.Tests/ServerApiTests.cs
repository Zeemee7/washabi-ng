using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Washabi.Shared;
using Xunit;

namespace Washabi.Server.Tests;

public sealed class ServerApiTests
{
    [Fact]
    public async Task EmptyLibrary_ShowsMarkedExamples_AndReleaseVersion()
    {
        using var factory = new WashabiServerFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/games");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.True(root.GetProperty("isExampleLibrary").GetBoolean());
        Assert.Equal(3, root.GetProperty("total").GetInt32());
        var items = root.GetProperty("items");
        Assert.Equal(["Doom", "Dune 2", "Goblins 3"], items.EnumerateArray().Select(e => e.GetProperty("title").GetString()).ToArray());
        foreach (var item in items.EnumerateArray())
        {
            Assert.True(item.GetProperty("isExample").GetBoolean());
            Assert.False(item.TryGetProperty("description", out _));
            Assert.True(item.TryGetProperty("thumbnailUrl", out _));
            Assert.True(item.TryGetProperty("releaseYear", out _));
            Assert.True(item.TryGetProperty("criticScore", out _));
            Assert.True(item.TryGetProperty("communityScore", out _));
            Assert.True(item.TryGetProperty("completionStatus", out _));
            Assert.True(item.TryGetProperty("sourceLibraries", out _));
        }

        var detail = await client.GetFromJsonAsync<JsonElement>("/api/games/example-doom");
        Assert.Equal("Doom", detail.GetProperty("title").GetString());
        Assert.True(detail.GetProperty("isExample").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(detail.GetProperty("description").GetString()));
        Assert.True(detail.GetProperty("storeLinks").GetArrayLength() > 0);
        Assert.True(detail.GetProperty("categories").GetArrayLength() > 0);
        Assert.Equal("Played", detail.GetProperty("completionStatus").GetString());
        Assert.Equal(92, detail.GetProperty("communityScore").GetInt32());

        var thumbnail = await client.GetAsync("/api/games/example-doom/thumbnail");
        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        Assert.Equal("image/svg+xml", thumbnail.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("<svg", await thumbnail.Content.ReadAsStringAsync());

        var facets = await client.GetFromJsonAsync<JsonElement>("/api/facets");
        Assert.Contains("Steam", facets.GetProperty("sources").EnumerateArray().Select(e => e.GetString()));
        Assert.Contains("GOG", facets.GetProperty("sources").EnumerateArray().Select(e => e.GetString()));

        var info = await client.GetFromJsonAsync<JsonElement>("/api/info");
        Assert.Equal(WashabiServerFactory.ServerVersion, info.GetProperty("version").GetString());
        Assert.Equal(WashabiProtocol.Version, info.GetProperty("protocolVersion").GetInt32());

        var health = await client.GetFromJsonAsync<JsonElement>("/health");
        Assert.Equal("ok", health.GetProperty("status").GetString());
        Assert.Equal(WashabiServerFactory.ServerVersion, health.GetProperty("version").GetString());
    }

    [Fact]
    public async Task SecurityHeaders_AreApplied()
    {
        using var factory = new WashabiServerFactory();
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/info");
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task SyncEndpoints_RequireApiKeyAndCompatibleProtocol()
    {
        using var factory = new WashabiServerFactory();

        using (var anonymous = factory.CreateClient())
        {
            var response = await anonymous.GetAsync("/api/sync/manifest");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using (var badKeyClient = factory.CreateClient())
        {
            badKeyClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "wrong");
            badKeyClient.DefaultRequestHeaders.Add(WashabiProtocol.VersionHeader, WashabiProtocol.Version.ToString());
            var response = await badKeyClient.GetAsync("/api/sync/manifest");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using (var noProtocol = factory.CreateClient())
        {
            noProtocol.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", WashabiServerFactory.ApiKey);
            var response = await noProtocol.GetAsync("/api/sync/manifest");
            Assert.Equal((HttpStatusCode)426, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Contains($"\"protocolVersion\":{WashabiProtocol.Version}", body);
        }

        using (var wrongProtocol = SyncTestHelpers.CreateAuthorizedClient(factory, protocolVersion: 999))
        {
            var response = await wrongProtocol.GetAsync("/api/sync/compatibility");
            Assert.Equal((HttpStatusCode)426, response.StatusCode);
        }

        using (var client = SyncTestHelpers.CreateAuthorizedClient(factory))
        {
            var compatibility = await client.GetFromJsonAsync<CompatibilityResponse>("/api/sync/compatibility");
            Assert.NotNull(compatibility);
            Assert.Equal(WashabiProtocol.Version, compatibility!.ProtocolVersion);
            Assert.Equal(WashabiServerFactory.ServerVersion, compatibility.ServerVersion);

            var manifest = await SyncTestHelpers.GetManifestAsync(client);
            Assert.Equal(WashabiProtocol.Version, manifest.ProtocolVersion);
            Assert.Equal(WashabiServerFactory.ServerVersion, manifest.ServerVersion);
            Assert.Empty(manifest.Games);
        }
    }

    [Fact]
    public async Task Sync_IsIncremental_AndDeletesOnlyOnComplete()
    {
        using var factory = new WashabiServerFactory();
        using var client = SyncTestHelpers.CreateAuthorizedClient(factory);

        var id1 = Guid.NewGuid().ToString("D");
        var id2 = Guid.NewGuid().ToString("D");
        var game1 = SyncTestHelpers.CreateGame(
            "Command & Conquer",
            releaseYear: 1995,
            criticScore: 90,
            dateAdded: "2026-03-01T12:00:00Z",
            sources: ["Steam", "GOG"],
            communityScore: 91,
            categories: ["Strategy", "RTS"],
            links:
            [
                new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/command_and_conquer" },
                new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2229/" }
            ]);

        var upload1 = await SyncTestHelpers.UploadAsync(client, id1, game1);
        Assert.Equal(HttpStatusCode.OK, upload1.StatusCode);
        var uploadBody = await upload1.Content.ReadFromJsonAsync<JsonElement>();
        var expectedHash = GameFingerprint.Compute(SyncTestHelpers.ToMetadata(game1));
        Assert.Equal(expectedHash, uploadBody.GetProperty("hash").GetString());

        var manifest = await SyncTestHelpers.GetManifestAsync(client);
        Assert.Single(manifest.Games);
        Assert.Equal(id1, manifest.Games[0].Id);
        Assert.Equal(expectedHash, manifest.Games[0].Hash);

        var list = await client.GetFromJsonAsync<JsonElement>("/api/games");
        Assert.False(list.GetProperty("isExampleLibrary").GetBoolean());
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var item = list.GetProperty("items")[0];
        Assert.Equal("Command & Conquer", item.GetProperty("title").GetString());
        Assert.False(item.GetProperty("isExample").GetBoolean());
        Assert.Equal(1995, item.GetProperty("releaseYear").GetInt32());
        Assert.Equal(90, item.GetProperty("criticScore").GetInt32());
        Assert.Equal(91, item.GetProperty("communityScore").GetInt32());
        Assert.Equal("Played", item.GetProperty("completionStatus").GetString());

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/games/{id1}");
        Assert.Equal("<p>A great game.</p>", detail.GetProperty("description").GetString());
        Assert.Equal(91, detail.GetProperty("communityScore").GetInt32());
        Assert.Equal("Played", detail.GetProperty("completionStatus").GetString());
        Assert.Equal(["GOG", "Steam"], detail.GetProperty("sourceLibraries").EnumerateArray().Select(e => e.GetString()!).ToArray());
        Assert.Equal(["RTS", "Strategy"], detail.GetProperty("categories").EnumerateArray().Select(e => e.GetString()!).ToArray());
        Assert.Equal(2, detail.GetProperty("storeLinks").GetArrayLength());
        Assert.Equal("2026-03-01T12:00:00.0000000Z", detail.GetProperty("dateAdded").GetString());

        var thumbnail = await client.GetAsync($"/api/games/{id1}/thumbnail");
        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        Assert.Equal("image/png", thumbnail.Content.Headers.ContentType?.MediaType);
        Assert.Equal(SyncTestHelpers.PngBytes, await thumbnail.Content.ReadAsByteArrayAsync());

        // Missing thumbnail in Washabi causes the manifest to report a missing hash so the game is re-transferred.
        File.Delete(Path.Combine(factory.DataDir, "covers", $"{id1}.bin"));
        manifest = await SyncTestHelpers.GetManifestAsync(client);
        Assert.Single(manifest.Games);
        Assert.Null(manifest.Games[0].Hash);

        var reupload = await SyncTestHelpers.UploadAsync(client, id1, game1);
        Assert.Equal(HttpStatusCode.OK, reupload.StatusCode);
        manifest = await SyncTestHelpers.GetManifestAsync(client);
        Assert.Equal(expectedHash, manifest.Games[0].Hash);

        // Upload a second game. It is already persisted before "complete" (resumable if sync is cancelled),
        // and only complete removes games that are no longer in Playnite.
        var game2 = SyncTestHelpers.CreateGame("Doom", includeThumbnail: false, thumbnailVersion: null);
        var upload2 = await SyncTestHelpers.UploadAsync(client, id2, game2);
        Assert.Equal(HttpStatusCode.OK, upload2.StatusCode);
        manifest = await SyncTestHelpers.GetManifestAsync(client);
        Assert.Equal(2, manifest.Games.Count);

        var complete = await client.PostAsJsonAsync("/api/sync/complete", new CompleteSyncRequest { RemovedIds = [id2] });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var completeBody = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, completeBody.GetProperty("removed").GetInt32());

        manifest = await SyncTestHelpers.GetManifestAsync(client);
        Assert.Single(manifest.Games);
        Assert.Equal(id1, manifest.Games[0].Id);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/games/{id2}")).StatusCode);

        var completeNone = await client.PostAsJsonAsync("/api/sync/complete", new CompleteSyncRequest { RemovedIds = [] });
        Assert.Equal(HttpStatusCode.OK, completeNone.StatusCode);
        Assert.Single((await SyncTestHelpers.GetManifestAsync(client)).Games);

        // Removing the last game brings back the example library.
        await client.PostAsJsonAsync("/api/sync/complete", new CompleteSyncRequest { RemovedIds = [id1] });
        var empty = await client.GetFromJsonAsync<JsonElement>("/api/games");
        Assert.True(empty.GetProperty("isExampleLibrary").GetBoolean());
        Assert.Equal(3, empty.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/games/{id1}")).StatusCode);
    }

    [Fact]
    public async Task GameEndpoints_FilterSearchSortAndPaginate()
    {
        using var factory = new WashabiServerFactory();
        using var client = SyncTestHelpers.CreateAuthorizedClient(factory);

        var games = new Dictionary<string, GameUpsertRequest>
        {
            [Guid.NewGuid().ToString("D")] = SyncTestHelpers.CreateGame(
                "Command & Conquer", 1995, 90, "2026-03-01T12:00:00Z", ["Steam", "GOG"], "Played", ["Strategy"],
                [new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/cnc" }], communityScore: 91),
            [Guid.NewGuid().ToString("D")] = SyncTestHelpers.CreateGame(
                "The Witcher 3", 2015, 93, "2026-02-01T12:00:00Z", ["GOG"], "Beaten", ["RPG"],
                [new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/witcher3" }], communityScore: 96),
            [Guid.NewGuid().ToString("D")] = SyncTestHelpers.CreateGame(
                "Doom", 1993, 87, "2026-01-01T12:00:00Z", ["Steam"], "Playing", ["Action"],
                [new StoreLinkDto { Name = "Steam", Url = "https://store.steampowered.com/app/2280/" }], communityScore: 90)
        };
        foreach (var pair in games)
        {
            var response = await SyncTestHelpers.UploadAsync(client, pair.Key, pair.Value);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        var list = await client.GetFromJsonAsync<JsonElement>("/api/games?page=1&pageSize=2");
        Assert.Equal(3, list.GetProperty("total").GetInt32());
        Assert.Equal(2, list.GetProperty("items").GetArrayLength());
        Assert.True(list.GetProperty("hasMore").GetBoolean());
        Assert.Equal("Command & Conquer", list.GetProperty("items")[0].GetProperty("title").GetString());

        var search = await client.GetFromJsonAsync<JsonElement>("/api/games?q=command%20and%20CONQUER");
        Assert.Equal(1, search.GetProperty("total").GetInt32());
        Assert.Equal("Command & Conquer", search.GetProperty("items")[0].GetProperty("title").GetString());

        var quoted = await client.GetFromJsonAsync<JsonElement>("/api/games?q=%22the%20witcher%22");
        Assert.Equal(1, quoted.GetProperty("total").GetInt32());

        var sorted = await client.GetFromJsonAsync<JsonElement>("/api/games?sort=title&order=asc");
        Assert.Equal(["Command & Conquer", "Doom", "The Witcher 3"],
            sorted.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("title").GetString()!).ToArray());

        var sortedByCommunity = await client.GetFromJsonAsync<JsonElement>("/api/games?sort=communityScore&order=desc");
        Assert.Equal(["The Witcher 3", "Command & Conquer", "Doom"],
            sortedByCommunity.GetProperty("items").EnumerateArray().Select(e => e.GetProperty("title").GetString()!).ToArray());

        var filtered = await client.GetFromJsonAsync<JsonElement>("/api/games?source=GOG&status=Beaten&category=RPG");
        Assert.Equal(1, filtered.GetProperty("total").GetInt32());
        Assert.Equal("The Witcher 3", filtered.GetProperty("items")[0].GetProperty("title").GetString());

        // Store links are detail metadata and are no longer a filter field.
        var ignoredLinkFilter = await client.GetFromJsonAsync<JsonElement>("/api/games?link=GOG");
        Assert.Equal(3, ignoredLinkFilter.GetProperty("total").GetInt32());

        var facets = await client.GetFromJsonAsync<JsonElement>("/api/facets");
        Assert.False(facets.TryGetProperty("storeLinks", out _));

        var ranged = await client.GetFromJsonAsync<JsonElement>(
            "/api/games?yearFrom=1990&yearTo=2000&scoreFrom=88&addedFrom=2026-02-01&addedTo=2026-03-01");
        Assert.Equal(1, ranged.GetProperty("total").GetInt32());
        Assert.Equal("Command & Conquer", ranged.GetProperty("items")[0].GetProperty("title").GetString());

        var communityFiltered = await client.GetFromJsonAsync<JsonElement>("/api/games?communityScoreFrom=92");
        Assert.Equal(1, communityFiltered.GetProperty("total").GetInt32());
        Assert.Equal("The Witcher 3", communityFiltered.GetProperty("items")[0].GetProperty("title").GetString());

        var facetsWithCommunity = await client.GetFromJsonAsync<JsonElement>("/api/facets");
        Assert.Equal(90, facetsWithCommunity.GetProperty("communityScoreMin").GetInt32());
        Assert.Equal(96, facetsWithCommunity.GetProperty("communityScoreMax").GetInt32());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/games?sort=bogus")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/games?addedFrom=nope")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/games?communityScoreFrom=90&communityScoreTo=80")).StatusCode);
    }

    [Fact]
    public async Task Sync_AcceptsLargeThumbnailsBeyondFiveMegabytes()
    {
        using var factory = new WashabiServerFactory();
        using var client = SyncTestHelpers.CreateAuthorizedClient(factory);
        var id = Guid.NewGuid().ToString("D");
        var largeImage = new byte[6 * 1024 * 1024];
        Array.Copy(SyncTestHelpers.PngBytes, largeImage, SyncTestHelpers.PngBytes.Length);
        var game = SyncTestHelpers.CreateGame("Large Cover Game");
        game.Thumbnail = new ThumbnailDto
        {
            ContentType = "image/png",
            DataBase64 = Convert.ToBase64String(largeImage)
        };

        var response = await SyncTestHelpers.UploadAsync(client, id, game);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var thumbnail = await client.GetAsync($"/api/games/{id}/thumbnail");
        Assert.Equal(HttpStatusCode.OK, thumbnail.StatusCode);
        Assert.Equal("image/png", thumbnail.Content.Headers.ContentType?.MediaType);
        Assert.Equal(largeImage.Length, (await thumbnail.Content.ReadAsByteArrayAsync()).Length);
    }

    [Fact]
    public async Task Sync_RejectsInvalidPayloads()
    {
        using var factory = new WashabiServerFactory();
        using var client = SyncTestHelpers.CreateAuthorizedClient(factory);
        var validId = Guid.NewGuid().ToString("D");

        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, "not-a-guid", SyncTestHelpers.CreateGame("Valid"))).StatusCode);

        var noTitle = SyncTestHelpers.CreateGame("Valid");
        noTitle.Title = " ";
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, noTitle)).StatusCode);

        var badScore = SyncTestHelpers.CreateGame("Valid", criticScore: 101);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badScore)).StatusCode);

        var badCommunityScore = SyncTestHelpers.CreateGame("Valid", communityScore: 101);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badCommunityScore)).StatusCode);

        var badYear = SyncTestHelpers.CreateGame("Valid", releaseYear: 99);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badYear)).StatusCode);

        var badDate = SyncTestHelpers.CreateGame("Valid", dateAdded: "not-a-date");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badDate)).StatusCode);

        var badLink = SyncTestHelpers.CreateGame("Valid", links: [new StoreLinkDto { Name = "X", Url = "javascript:alert(1)" }]);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badLink)).StatusCode);

        var badThumbnail = SyncTestHelpers.CreateGame("Valid");
        badThumbnail.Thumbnail = new ThumbnailDto { ContentType = "image/png", DataBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("not png")) };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badThumbnail)).StatusCode);

        var badContentType = SyncTestHelpers.CreateGame("Valid");
        badContentType.Thumbnail = new ThumbnailDto { ContentType = "image/svg+xml", DataBase64 = SyncTestHelpers.PngBase64 };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, badContentType)).StatusCode);

        var missingDescription = SyncTestHelpers.CreateGame("Valid");
        missingDescription.Description = null!;
        Assert.Equal(HttpStatusCode.BadRequest,
            (await SyncTestHelpers.UploadAsync(client, validId, missingDescription)).StatusCode);

        using var malformed = new HttpRequestMessage(HttpMethod.Put, $"/api/sync/games/{validId}")
        {
            Content = new StringContent("{broken", Encoding.UTF8, "application/json")
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(malformed)).StatusCode);

        var badRemove = await client.PostAsJsonAsync("/api/sync/complete", new CompleteSyncRequest { RemovedIds = ["not-a-guid"] });
        Assert.Equal(HttpStatusCode.BadRequest, badRemove.StatusCode);

        var whitespaceLink = SyncTestHelpers.CreateGame(
            "Valid",
            links: [new StoreLinkDto { Name = "GOG", Url = "  https://www.gog.com/game/doom  " }]);
        var whitespaceLinkResponse = await SyncTestHelpers.UploadAsync(client, validId, whitespaceLink);
        Assert.Equal(HttpStatusCode.OK, whitespaceLinkResponse.StatusCode);
    }

    [Fact]
    public async Task HandlesFiveThousandStoredGamesSmoothly()
    {
        using var factory = new WashabiServerFactory();
        using var client = factory.CreateClient();
        // Trigger host/DB initialization.
        await client.GetAsync("/health");

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(factory.DataDir, "washabi.db")
        }.ToString();
        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using var insertGame = connection.CreateCommand();
            insertGame.Transaction = transaction;
            insertGame.CommandText = """
                INSERT INTO games (id, title, description, release_year, critic_score, community_score, date_added,
                                   completion_status, thumbnail_version, thumbnail_content_type)
                VALUES ($id, $title, '', $year, $score, $communityScore, $date, 'Played', NULL, NULL);
                """;
            var pId = insertGame.CreateParameter();
            pId.ParameterName = "$id";
            insertGame.Parameters.Add(pId);
            var pTitle = insertGame.CreateParameter();
            pTitle.ParameterName = "$title";
            insertGame.Parameters.Add(pTitle);
            var pYear = insertGame.CreateParameter();
            pYear.ParameterName = "$year";
            insertGame.Parameters.Add(pYear);
            var pScore = insertGame.CreateParameter();
            pScore.ParameterName = "$score";
            insertGame.Parameters.Add(pScore);
            var pCommunityScore = insertGame.CreateParameter();
            pCommunityScore.ParameterName = "$communityScore";
            insertGame.Parameters.Add(pCommunityScore);
            var pDate = insertGame.CreateParameter();
            pDate.ParameterName = "$date";
            insertGame.Parameters.Add(pDate);

            using var insertSource = connection.CreateCommand();
            insertSource.Transaction = transaction;
            insertSource.CommandText = "INSERT INTO game_sources (game_id, value) VALUES ($id, 'Steam');";
            var sId = insertSource.CreateParameter();
            sId.ParameterName = "$id";
            insertSource.Parameters.Add(sId);

            var baseDate = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
            for (var index = 0; index < 5000; index++)
            {
                var id = Guid.NewGuid().ToString("D");
                pId.Value = id;
                pTitle.Value = index % 50 == 0 ? $"Command & Conquer {index}" : $"Library Game {index}";
                pYear.Value = 1990 + index % 35;
                pScore.Value = index % 101;
                pCommunityScore.Value = (index * 7) % 101;
                pDate.Value = baseDate.AddMinutes(index).ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'");
                insertGame.ExecuteNonQuery();
                sId.Value = id;
                insertSource.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        var stopwatch = Stopwatch.StartNew();
        var list = await client.GetFromJsonAsync<JsonElement>("/api/games?page=1&pageSize=60");
        stopwatch.Stop();
        Assert.Equal(5000, list.GetProperty("total").GetInt32());
        Assert.Equal(60, list.GetProperty("items").GetArrayLength());
        Assert.True(list.GetProperty("hasMore").GetBoolean());
        Assert.True(stopwatch.ElapsedMilliseconds < 2000, $"First page took {stopwatch.ElapsedMilliseconds} ms");

        stopwatch.Restart();
        var search = await client.GetFromJsonAsync<JsonElement>("/api/games?q=command%20and%20conquer&sort=criticScore&order=desc");
        stopwatch.Stop();
        Assert.Equal(100, search.GetProperty("total").GetInt32());
        Assert.True(stopwatch.ElapsedMilliseconds < 2000, $"Search took {stopwatch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task ExistingDatabaseWithoutCommunityScore_IsMigratedInPlace()
    {
        using var factory = new WashabiServerFactory();
        Directory.CreateDirectory(factory.DataDir);
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(factory.DataDir, "washabi.db")
        }.ToString();
        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE games (
                    id TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    description TEXT NOT NULL,
                    release_year INTEGER NULL,
                    critic_score INTEGER NULL,
                    date_added TEXT NOT NULL,
                    completion_status TEXT NULL,
                    thumbnail_version TEXT NULL,
                    thumbnail_content_type TEXT NULL
                );
                INSERT INTO games (id, title, description, release_year, critic_score, date_added)
                VALUES ('20000000-0000-0000-0000-000000000001', 'Legacy Game', '', 1995, 88, '2026-01-01T00:00:00.0000000Z');
                """;
            command.ExecuteNonQuery();
        }

        using var client = factory.CreateClient();
        var list = await client.GetFromJsonAsync<JsonElement>("/api/games");
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var item = list.GetProperty("items")[0];
        Assert.Equal("Legacy Game", item.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("communityScore").ValueKind);
    }
}
