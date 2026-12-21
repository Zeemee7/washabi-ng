using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Washabi.Shared;

namespace Washabi.Plugin.Core
{
    public sealed class HttpWashabiSyncApi : IWashabiSyncApi, IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly bool _ownsClient;
        private readonly Uri _baseUri;
        private readonly string _apiKey;

        public HttpWashabiSyncApi(string serverUrl, string apiKey, HttpClient httpClient = null)
        {
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var baseUri) ||
                (baseUri.Scheme != Uri.UriSchemeHttp && baseUri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("Server URL must be an absolute http or https URL.", nameof(serverUrl));
            }

            _baseUri = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/", UriKind.Absolute);
            _apiKey = apiKey ?? string.Empty;
            if (httpClient == null)
            {
                _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
                _ownsClient = true;
            }
            else
            {
                _httpClient = httpClient;
                _ownsClient = false;
            }
        }

        public async Task<CompatibilityResponse> CheckCompatibilityAsync(CancellationToken cancellationToken)
        {
            using (var request = CreateRequest(HttpMethod.Get, "api/sync/compatibility"))
            using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                EnsureSuccess(response, body);
                var result = Deserialize<CompatibilityResponse>(body);
                if (result == null || result.ProtocolVersion != WashabiProtocol.Version)
                {
                    throw new WashabiIncompatibleException(
                        "The Playnite plugin and the Washabi server use incompatible sync protocols.",
                        result?.ProtocolVersion,
                        result?.ServerVersion);
                }

                return result;
            }
        }

        public async Task<ManifestResponse> GetManifestAsync(CancellationToken cancellationToken)
        {
            using (var request = CreateRequest(HttpMethod.Get, "api/sync/manifest"))
            using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                EnsureSuccess(response, body);
                var result = Deserialize<ManifestResponse>(body);
                if (result == null || result.ProtocolVersion != WashabiProtocol.Version)
                {
                    throw new WashabiIncompatibleException(
                        "The Playnite plugin and the Washabi server use incompatible sync protocols.",
                        result?.ProtocolVersion,
                        result?.ServerVersion);
                }

                return result;
            }
        }

        public async Task UploadGameAsync(string id, GameUpsertRequest game, CancellationToken cancellationToken)
        {
            var json = Serialize(game);
            var path = "api/sync/games/" + Uri.EscapeDataString(id);
            using (var request = CreateRequest(HttpMethod.Put, path))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    EnsureSuccess(response, body);
                }
            }
        }

        public async Task CompleteSyncAsync(CompleteSyncRequest requestBody, CancellationToken cancellationToken)
        {
            var json = Serialize(requestBody);
            using (var request = CreateRequest(HttpMethod.Post, "api/sync/complete"))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    EnsureSuccess(response, body);
                }
            }
        }

        private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
        {
            var request = new HttpRequestMessage(method, new Uri(_baseUri, relativePath));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Headers.TryAddWithoutValidation(
                WashabiProtocol.VersionHeader,
                WashabiProtocol.Version.ToString());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return request;
        }

        private static string Serialize<T>(T value)
        {
            var serializer = new DataContractJsonSerializer(typeof(T));
            using (var memory = new MemoryStream())
            {
                serializer.WriteObject(memory, value);
                return Encoding.UTF8.GetString(memory.ToArray());
            }
        }

        private static T Deserialize<T>(string body) where T : class
        {
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(T));
                using (var memory = new MemoryStream(Encoding.UTF8.GetBytes(body)))
                {
                    return serializer.ReadObject(memory) as T;
                }
            }
            catch (Exception exception)
            {
                throw new WashabiSyncException("The Washabi server returned an invalid response.", exception);
            }
        }

        private static void EnsureSuccess(HttpResponseMessage response, string body)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new WashabiAuthenticationException(
                    "The Washabi server rejected the API key. Check the Washabi Sync settings.");
            }

            if ((int)response.StatusCode == 426)
            {
                ErrorEnvelope envelope = null;
                try
                {
                    envelope = Deserialize<ErrorEnvelope>(body);
                }
                catch (WashabiSyncException)
                {
                    // Ignore malformed error bodies.
                }

                throw new WashabiIncompatibleException(
                    "The Playnite plugin and the Washabi server use incompatible sync protocols. Update the plugin or server.",
                    envelope?.ProtocolVersion,
                    envelope?.ServerVersion);
            }

            var message = "Washabi server request failed with HTTP " + (int)response.StatusCode + ".";
            try
            {
                var envelope = Deserialize<ApiError>(body);
                if (!string.IsNullOrWhiteSpace(envelope?.Error))
                {
                    message += " " + envelope.Error;
                }
            }
            catch (WashabiSyncException)
            {
                // Ignore non-JSON error bodies.
            }

            throw new WashabiSyncException(message);
        }

        [DataContract]
        private sealed class ErrorEnvelope
        {
            [DataMember(Name = "error")]
            public string Error { get; set; }

            [DataMember(Name = "protocolVersion")]
            public int? ProtocolVersion { get; set; }

            [DataMember(Name = "serverVersion")]
            public string ServerVersion { get; set; }
        }

        public void Dispose()
        {
            if (_ownsClient)
            {
                _httpClient.Dispose();
            }
        }
    }
}
