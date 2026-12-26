using Washabi.Shared;

namespace Washabi.Plugin.Core.Tests;

internal sealed class FakeSyncServer : IWashabiSyncApi
{
    public Dictionary<string, string?> Hashes { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> UploadedIds { get; } = new();
    public List<CompleteSyncRequest> CompleteRequests { get; } = new();
    public int ProtocolVersion { get; set; } = WashabiProtocol.Version;
    public Exception? ManifestException { get; set; }
    public Action<string>? OnUpload { get; set; }
    public Func<string, CancellationToken, Task>? BeforeUpload { get; set; }

    public Task<CompatibilityResponse> CheckCompatibilityAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(new CompatibilityResponse
        {
            ProtocolVersion = ProtocolVersion,
            ServerVersion = "test"
        });
    }

    public Task<ManifestResponse> GetManifestAsync(CancellationToken cancellationToken)
    {
        if (ManifestException != null)
        {
            throw ManifestException;
        }

        return Task.FromResult(new ManifestResponse
        {
            ProtocolVersion = ProtocolVersion,
            ServerVersion = "test",
            Games = Hashes.Select(pair => new GameManifestEntry { Id = pair.Key, Hash = pair.Value }).ToList()
        });
    }

    public async Task UploadGameAsync(string id, GameUpsertRequest request, CancellationToken cancellationToken)
    {
        if (BeforeUpload != null)
        {
            await BeforeUpload(id, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        UploadedIds.Add(id);
        var metadata = new GameMetadataDto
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
        var hash = GameFingerprint.Compute(metadata);
        if (request.Thumbnail != null && request.ThumbnailVersion != null)
        {
            // Simulate a server whose cover was persisted successfully.
            Hashes[id] = hash;
        }
        else if (request.Thumbnail == null && request.ThumbnailVersion != null)
        {
            // Server has metadata but missing required thumbnail data.
            Hashes[id] = null;
        }
        else
        {
            Hashes[id] = hash;
        }

        OnUpload?.Invoke(id);
    }

    public Task CompleteSyncAsync(CompleteSyncRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CompleteRequests.Add(request);
        foreach (var id in request.RemovedIds)
        {
            Hashes.Remove(id);
        }

        return Task.CompletedTask;
    }
}
