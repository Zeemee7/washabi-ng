using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Washabi.Shared;

namespace Washabi.Plugin.Core
{
    public class WashabiSyncException : Exception
    {
        public WashabiSyncException(string message) : base(message)
        {
        }

        public WashabiSyncException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }

    public sealed class WashabiAuthenticationException : WashabiSyncException
    {
        public WashabiAuthenticationException(string message) : base(message)
        {
        }
    }

    public sealed class WashabiIncompatibleException : WashabiSyncException
    {
        public WashabiIncompatibleException(string message, int? serverProtocolVersion = null, string serverVersion = null)
            : base(message)
        {
            ServerProtocolVersion = serverProtocolVersion;
            ServerVersion = serverVersion;
        }

        public int? ServerProtocolVersion { get; }
        public string ServerVersion { get; }
    }

    public interface IWashabiSyncApi
    {
        Task<CompatibilityResponse> CheckCompatibilityAsync(CancellationToken cancellationToken);
        Task<ManifestResponse> GetManifestAsync(CancellationToken cancellationToken);
        Task UploadGameAsync(string id, GameUpsertRequest request, CancellationToken cancellationToken);
        Task CompleteSyncAsync(CompleteSyncRequest request, CancellationToken cancellationToken);
    }

    public sealed class SyncProgressState
    {
        public string Text { get; set; }
        public double Value { get; set; }
        public double Total { get; set; }
        public bool Indeterminate { get; set; }
    }

    public interface ISyncProgress
    {
        void Update(SyncProgressState state);
        void Hide();
    }

    public sealed class SyncResult
    {
        public int Uploaded { get; set; }
        public int Unchanged { get; set; }
        public int Removed { get; set; }
        public List<string> UploadedIds { get; set; } = new List<string>();
    }
}
