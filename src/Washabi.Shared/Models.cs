using System.Collections.Generic;
using System.Runtime.Serialization;

namespace Washabi.Shared
{
    [DataContract]
    public class StoreLinkDto
    {
        [DataMember(Name = "name")]
        public string Name { get; set; }

        [DataMember(Name = "url")]
        public string Url { get; set; }
    }

    [DataContract]
    public class ThumbnailDto
    {
        [DataMember(Name = "contentType")]
        public string ContentType { get; set; }

        [DataMember(Name = "dataBase64")]
        public string DataBase64 { get; set; }
    }

    [DataContract]
    public class GameMetadataDto
    {
        [DataMember(Name = "title")]
        public string Title { get; set; }

        [DataMember(Name = "description")]
        public string Description { get; set; }

        [DataMember(Name = "releaseYear")]
        public int? ReleaseYear { get; set; }

        [DataMember(Name = "sourceLibraries")]
        public List<string> SourceLibraries { get; set; } = new List<string>();

        [DataMember(Name = "criticScore")]
        public int? CriticScore { get; set; }

        [DataMember(Name = "communityScore")]
        public int? CommunityScore { get; set; }

        [DataMember(Name = "dateAdded")]
        public string DateAdded { get; set; }

        [DataMember(Name = "storeLinks")]
        public List<StoreLinkDto> StoreLinks { get; set; } = new List<StoreLinkDto>();

        [DataMember(Name = "completionStatus")]
        public string CompletionStatus { get; set; }

        [DataMember(Name = "categories")]
        public List<string> Categories { get; set; } = new List<string>();

        [DataMember(Name = "thumbnailVersion")]
        public string ThumbnailVersion { get; set; }
    }

    [DataContract]
    public class GameUpsertRequest : GameMetadataDto
    {
        [DataMember(Name = "thumbnail")]
        public ThumbnailDto Thumbnail { get; set; }
    }

    [DataContract]
    public class GameManifestEntry
    {
        [DataMember(Name = "id")]
        public string Id { get; set; }

        [DataMember(Name = "hash")]
        public string Hash { get; set; }
    }

    [DataContract]
    public class ManifestResponse
    {
        [DataMember(Name = "protocolVersion")]
        public int ProtocolVersion { get; set; }

        [DataMember(Name = "serverVersion")]
        public string ServerVersion { get; set; }

        [DataMember(Name = "games")]
        public List<GameManifestEntry> Games { get; set; } = new List<GameManifestEntry>();
    }

    [DataContract]
    public class CompleteSyncRequest
    {
        [DataMember(Name = "removedIds")]
        public List<string> RemovedIds { get; set; } = new List<string>();
    }

    [DataContract]
    public class CompatibilityResponse
    {
        [DataMember(Name = "protocolVersion")]
        public int ProtocolVersion { get; set; }

        [DataMember(Name = "serverVersion")]
        public string ServerVersion { get; set; }
    }

    [DataContract]
    public class ApiError
    {
        [DataMember(Name = "error")]
        public string Error { get; set; }
    }
}
