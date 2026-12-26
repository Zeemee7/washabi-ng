using Washabi.Shared;
using Xunit;

namespace Washabi.Plugin.Core.Tests;

public sealed class SyncEngineTests
{
    private sealed class RecordingProgress : ISyncProgress
    {
        public List<SyncProgressState> Updates { get; } = new();
        public int HideCount { get; private set; }

        public void Update(SyncProgressState state) => Updates.Add(state);
        public void Hide() => HideCount++;
    }

    private static LocalGame CreateGame(
        string id,
        string title,
        string source = "Steam",
        DateTimeOffset? added = null,
        int? criticScore = 90,
        bool hidden = false,
        bool withThumbnail = true,
        int? communityScore = 85)
    {
        return new LocalGame
        {
            Id = id,
            Title = title,
            Description = "<p>Desc</p>",
            ReleaseYear = 1995,
            SourceLibraries = [source],
            CriticScore = criticScore,
            CommunityScore = communityScore,
            DateAdded = added ?? new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero),
            CompletionStatus = "Played",
            Categories = ["Strategy"],
            StoreLinks = [new StoreLinkDto { Name = "GOG", Url = "https://www.gog.com/game/" + id }],
            ThumbnailVersion = withThumbnail ? "file:cover.png:10:20" : null,
            ThumbnailLoader = withThumbnail
                ? _ => Task.FromResult(new ThumbnailPayload { Bytes = [1, 2, 3], ContentType = "image/png" })
                : null,
            IsHidden = hidden
        };
    }

    private static LocalGameGroup Group(params LocalGame[] games) => new() { Games = games.ToList() };

    [Fact]
    public async Task FirstSync_UploadsAll_ReportsProgress_AndCompletes()
    {
        var server = new FakeSyncServer();
        var engine = new WashabiSyncEngine(server);
        var progress = new RecordingProgress();
        var groups = new[]
        {
            Group(CreateGame("id-1", "Command & Conquer")),
            Group(CreateGame("id-2", "Doom"))
        };

        var result = await engine.SyncAsync(groups, progress, CancellationToken.None);

        Assert.Equal(2, result.Uploaded);
        Assert.Equal(0, result.Unchanged);
        Assert.Equal(0, result.Removed);
        Assert.Equal(["id-1", "id-2"], server.UploadedIds.OrderBy(id => id));
        Assert.Single(server.CompleteRequests);
        Assert.Empty(server.CompleteRequests[0].RemovedIds);
        Assert.Contains(progress.Updates, update => update.Text == "Synced 0/2 games to Washabi");
        Assert.Contains(progress.Updates, update => update.Text == "Synced 1/2 games to Washabi");
        Assert.Contains(progress.Updates, update => update.Text == "Synced 2/2 games to Washabi");
        Assert.All(server.Hashes.Values, hash => Assert.NotNull(hash));
    }

    [Fact]
    public async Task SecondSync_IsIncremental_AndDoesNotLoadUnchangedThumbnails()
    {
        var server = new FakeSyncServer();
        var engine = new WashabiSyncEngine(server);
        var thumbCalls = 0;
        var game = CreateGame("id-1", "Command & Conquer");
        game.ThumbnailLoader = _ =>
        {
            thumbCalls++;
            return Task.FromResult(new ThumbnailPayload { Bytes = [1, 2, 3], ContentType = "image/png" });
        };

        await engine.SyncAsync([Group(game)], new RecordingProgress(), CancellationToken.None);
        Assert.Equal(1, thumbCalls);

        var secondResult = await engine.SyncAsync([Group(game)], new RecordingProgress(), CancellationToken.None);
        Assert.Equal(0, secondResult.Uploaded);
        Assert.Equal(1, secondResult.Unchanged);
        Assert.Equal(1, thumbCalls);
        Assert.Equal(2, server.CompleteRequests.Count);
        Assert.Empty(server.CompleteRequests[1].RemovedIds);

        var changed = CreateGame("id-1", "Command & Conquer Remastered");
        var thirdResult = await engine.SyncAsync([Group(changed)], new RecordingProgress(), CancellationToken.None);
        Assert.Equal(1, thirdResult.Uploaded);
        Assert.Equal(0, thirdResult.Unchanged);
    }

    [Fact]
    public async Task RemovedGames_AreOnlyDeletedThroughCompleteAfterUploads()
    {
        var server = new FakeSyncServer();
        server.Hashes["old-game"] = "existing-hash";
        var engine = new WashabiSyncEngine(server);

        var result = await engine.SyncAsync(
            [Group(CreateGame("new-game", "New Game"))],
            new RecordingProgress(),
            CancellationToken.None);

        Assert.Equal(1, result.Uploaded);
        Assert.Equal(1, result.Removed);
        Assert.Single(server.CompleteRequests);
        Assert.Equal(["old-game"], server.CompleteRequests[0].RemovedIds);
        Assert.False(server.Hashes.ContainsKey("old-game"));
        Assert.True(server.Hashes.ContainsKey("new-game"));
    }

    [Fact]
    public async Task MissingMetadataInWashabi_TriggersTransfer()
    {
        var server = new FakeSyncServer();
        server.Hashes["id-1"] = null;
        var engine = new WashabiSyncEngine(server);

        var result = await engine.SyncAsync(
            [Group(CreateGame("id-1", "Command & Conquer"))],
            new RecordingProgress(),
            CancellationToken.None);

        Assert.Equal(1, result.Uploaded);
        Assert.Single(server.UploadedIds);
    }

    [Fact]
    public async Task CancelledSync_KeepsTransferredGames_AndResumesWithoutResending()
    {
        var server = new FakeSyncServer();
        var engine = new WashabiSyncEngine(server);
        using var cts = new CancellationTokenSource();

        server.BeforeUpload = (id, token) =>
        {
            if (id == "id-2")
            {
                cts.Cancel();
                token.ThrowIfCancellationRequested();
            }

            return Task.CompletedTask;
        };

        var games = new[]
        {
            Group(CreateGame("id-1", "Game One")),
            Group(CreateGame("id-2", "Game Two"))
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.SyncAsync(games, new RecordingProgress(), cts.Token));

        Assert.Equal(["id-1"], server.UploadedIds);
        Assert.Empty(server.CompleteRequests);
        Assert.True(server.Hashes.ContainsKey("id-1"));

        // Resume with a fresh token: the already transferred game is skipped.
        server.BeforeUpload = null;
        var progress = new RecordingProgress();
        var result = await engine.SyncAsync(games, progress, CancellationToken.None);

        Assert.Equal(1, result.Uploaded);
        Assert.Equal(1, result.Unchanged);
        Assert.Equal(["id-1", "id-2"], server.UploadedIds);
        Assert.Single(server.CompleteRequests);
        Assert.Contains(progress.Updates, update => update.Text == "Synced 0/1 games to Washabi");
        Assert.Contains(progress.Updates, update => update.Text == "Synced 1/1 games to Washabi");
    }

    [Fact]
    public async Task IncompatibleServerOrAuthFailure_PreventsUploadsAndDeletion()
    {
        var incompatible = new FakeSyncServer { ProtocolVersion = 99 };
        var engine = new WashabiSyncEngine(incompatible);
        await Assert.ThrowsAsync<WashabiIncompatibleException>(
            () => engine.SyncAsync([Group(CreateGame("id-1", "Game"))], new RecordingProgress(), CancellationToken.None));
        Assert.Empty(incompatible.UploadedIds);
        Assert.Empty(incompatible.CompleteRequests);

        var unauthorized = new FakeSyncServer { ManifestException = new WashabiAuthenticationException("bad key") };
        engine = new WashabiSyncEngine(unauthorized);
        await Assert.ThrowsAsync<WashabiAuthenticationException>(
            () => engine.SyncAsync([Group(CreateGame("id-1", "Game"))], new RecordingProgress(), CancellationToken.None));
        Assert.Empty(unauthorized.UploadedIds);
        Assert.Empty(unauthorized.CompleteRequests);
    }

    [Fact]
    public async Task DuplicateHiderGroups_AreRepresentedOnce_WithCombinedSources()
    {
        var server = new FakeSyncServer();
        var engine = new WashabiSyncEngine(server);
        var hiddenDuplicate = CreateGame("copy-gog", "Command & Conquer", source: "GOG", hidden: true);
        var visible = CreateGame("copy-steam", "Command & Conquer", source: "Steam");
        var manualHidden = CreateGame("hidden", "Secret Game", hidden: true);
        var duplicateHiddenFirst = CreateGame("copy-hidden", "Dune 2", source: "Epic", hidden: true);
        var duplicateVisibleSecond = CreateGame("copy-visible", "Dune 2", source: "GOG");

        var groups = new[]
        {
            Group(hiddenDuplicate, visible),
            Group(manualHidden),
            Group(duplicateHiddenFirst, duplicateVisibleSecond)
        };

        var result = await engine.SyncAsync(groups, new RecordingProgress(), CancellationToken.None);

        Assert.Equal(2, result.Uploaded);
        Assert.Equal(["copy-steam", "copy-visible"], server.UploadedIds.OrderBy(id => id));
        Assert.DoesNotContain("copy-gog", server.UploadedIds);
        Assert.DoesNotContain("hidden", server.UploadedIds);
    }

    [Fact]
    public void LibraryResolver_CombinesDuplicateSourcesAndSkipsHiddenGroups()
    {
        var groups = new[]
        {
            Group(
                CreateGame("a", "Game A", source: "Steam"),
                CreateGame("b", "Game A", source: "GOG", hidden: true)),
            Group(CreateGame("c", "Hidden Game", hidden: true))
        };

        var resolved = LibraryResolver.Resolve(groups);

        var game = Assert.Single(resolved);
        Assert.Equal("a", game.Id);
        Assert.Equal(["GOG", "Steam"], game.SourceLibraries);
        Assert.Equal(85, game.CommunityScore);
    }

    [Fact]
    public async Task ThumbnailPayload_IsSentAsBase64()
    {
        var captured = new List<GameUpsertRequest>();
        var server = new FakeSyncServer();
        var wrapper = new CapturingApi(server, captured);
        var engine = new WashabiSyncEngine(wrapper);

        await engine.SyncAsync(
            [Group(CreateGame("id-1", "Game"))],
            new RecordingProgress(),
            CancellationToken.None);

        var request = Assert.Single(captured);
        Assert.NotNull(request.Thumbnail);
        Assert.Equal("image/png", request.Thumbnail!.ContentType);
        Assert.Equal([1, 2, 3], Convert.FromBase64String(request.Thumbnail.DataBase64));
        Assert.Equal("2026-03-01T12:00:00.0000000Z", request.DateAdded);
        Assert.Equal(85, request.CommunityScore);
    }

    [Fact]
    public void ProgressFormat_MatchesRequiredExample()
    {
        Assert.Equal("Synced 50/233 games to Washabi", WashabiSyncEngine.FormatSyncedProgress(50, 233));
    }

    private sealed class CapturingApi : IWashabiSyncApi
    {
        private readonly IWashabiSyncApi _inner;
        private readonly List<GameUpsertRequest> _captured;

        public CapturingApi(IWashabiSyncApi inner, List<GameUpsertRequest> captured)
        {
            _inner = inner;
            _captured = captured;
        }

        public Task<CompatibilityResponse> CheckCompatibilityAsync(CancellationToken cancellationToken) => _inner.CheckCompatibilityAsync(cancellationToken);
        public Task<ManifestResponse> GetManifestAsync(CancellationToken cancellationToken) => _inner.GetManifestAsync(cancellationToken);
        public Task CompleteSyncAsync(CompleteSyncRequest request, CancellationToken cancellationToken) => _inner.CompleteSyncAsync(request, cancellationToken);

        public Task UploadGameAsync(string id, GameUpsertRequest request, CancellationToken cancellationToken)
        {
            _captured.Add(request);
            return _inner.UploadGameAsync(id, request, cancellationToken);
        }
    }
}
