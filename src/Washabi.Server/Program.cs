using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.Json;
using Washabi.Server;
using Washabi.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Limits.MaxRequestBodySize = 36 * 1024 * 1024;
});

builder.Services.AddSingleton(sp => WashabiOptions.FromConfiguration(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(sp => new ServerInfo(sp.GetRequiredService<WashabiOptions>().Version));
builder.Services.AddSingleton<GameStore>();
builder.Services.AddSingleton<ExampleLibrary>();
builder.Services.Configure<JsonOptions>(json =>
{
    json.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    json.SerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});

var app = builder.Build();
var serverInfo = app.Services.GetRequiredService<ServerInfo>();
app.Services.GetRequiredService<GameStore>().Initialize();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok", version = serverInfo.Version }));

app.MapGet("/api/info", () => Results.Ok(new
{
    version = serverInfo.Version,
    protocolVersion = WashabiProtocol.Version
}));

app.MapGet("/api/games", (HttpRequest request, GameStore store, ExampleLibrary examples) =>
{
    if (!GameQuery.TryParse(request, out var query, out var error))
    {
        return Results.BadRequest(new ApiError { Error = error ?? "Invalid query." });
    }

    var all = store.GetAllGames();
    var isExampleLibrary = all.Count == 0;
    if (isExampleLibrary)
    {
        all = [.. examples.Games];
    }

    var (items, total) = LibraryQueryService.Query(all, query);
    var response = new GameListResponse
    {
        Items = items,
        Total = total,
        Page = query.Page,
        PageSize = query.PageSize,
        HasMore = (long)query.Page * query.PageSize < total,
        IsExampleLibrary = isExampleLibrary
    };
    return Results.Ok(response);
});

app.MapGet("/api/facets", (GameStore store, ExampleLibrary examples) =>
{
    var all = store.GetAllGames();
    if (all.Count == 0)
    {
        all = [.. examples.Games];
    }

    return Results.Ok(LibraryQueryService.BuildFacets(all));
});

app.MapGet("/api/games/{id}", (string id, GameStore store, ExampleLibrary examples) =>
{
    var normalizedId = id.Trim().ToLowerInvariant();
    if (store.CountGames() == 0)
    {
        var example = examples.Find(normalizedId);
        if (example != null)
        {
            return Results.Ok(LibraryQueryService.ToDetail(example));
        }
    }

    var game = store.GetGame(normalizedId);
    return game == null
        ? Results.NotFound(new ApiError { Error = "Game not found." })
        : Results.Ok(LibraryQueryService.ToDetail(game));
});

app.MapGet("/api/games/{id}/thumbnail", (string id, HttpResponse response, GameStore store, ExampleLibrary examples) =>
{
    var normalizedId = id.Trim().ToLowerInvariant();
    if (store.CountGames() == 0)
    {
        var exampleThumbnail = examples.OpenThumbnail(normalizedId);
        if (exampleThumbnail != null)
        {
            response.Headers.CacheControl = "public, max-age=86400";
            return Results.Stream(exampleThumbnail.Value.Stream, exampleThumbnail.Value.ContentType);
        }
    }

    var game = store.GetGame(normalizedId);
    if (game == null || string.IsNullOrWhiteSpace(game.ThumbnailContentType))
    {
        return Results.NotFound();
    }

    var coverPath = store.GetCoverPath(normalizedId);
    if (!File.Exists(coverPath))
    {
        return Results.NotFound();
    }

    response.Headers.CacheControl = "public, max-age=86400, immutable";
    return Results.File(coverPath, game.ThumbnailContentType);
});

app.MapGet("/api/sync/compatibility", (HttpContext context, WashabiOptions opts) =>
{
    var authError = AuthorizeSync(context.Request, opts, serverInfo);
    if (authError != null)
    {
        return authError;
    }

    return Results.Ok(new CompatibilityResponse
    {
        ProtocolVersion = WashabiProtocol.Version,
        ServerVersion = serverInfo.Version
    });
});

app.MapGet("/api/sync/manifest", (HttpContext context, WashabiOptions opts, GameStore store) =>
{
    var authError = AuthorizeSync(context.Request, opts, serverInfo);
    if (authError != null)
    {
        return authError;
    }

    var manifest = new ManifestResponse
    {
        ProtocolVersion = WashabiProtocol.Version,
        ServerVersion = serverInfo.Version,
        Games = store.GetManifest()
    };
    return Results.Ok(manifest);
});

app.MapPut("/api/sync/games/{id}", async (string id, HttpContext context, WashabiOptions opts, GameStore store) =>
{
    var authError = AuthorizeSync(context.Request, opts, serverInfo);
    if (authError != null)
    {
        return authError;
    }

    if (!GamePayloadValidator.TryNormalizeId(id, out var normalizedId))
    {
        return Results.BadRequest(new ApiError { Error = "Game id must be a GUID." });
    }

    GameUpsertRequest? request;
    try
    {
        request = await context.Request.ReadFromJsonAsync<GameUpsertRequest>();
    }
    catch (System.Text.Json.JsonException)
    {
        return Results.BadRequest(new ApiError { Error = "Invalid JSON body." });
    }

    if (!GamePayloadValidator.TryValidate(request, out var thumbnailBytes, out var validationError))
    {
        return Results.BadRequest(new ApiError { Error = validationError ?? "Invalid game payload." });
    }

    var metadata = new GameMetadataDto
    {
        Title = request!.Title,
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
    var saved = store.Upsert(
        normalizedId,
        metadata,
        thumbnailBytes,
        thumbnailBytes != null ? request.Thumbnail!.ContentType.Trim().ToLowerInvariant() : null);
    return Results.Ok(new { id = saved.Id, hash = store.GetManifestHash(saved) });
});

app.MapPost("/api/sync/complete", async (HttpContext context, WashabiOptions opts, GameStore store) =>
{
    var authError = AuthorizeSync(context.Request, opts, serverInfo);
    if (authError != null)
    {
        return authError;
    }

    CompleteSyncRequest? request;
    try
    {
        request = await context.Request.ReadFromJsonAsync<CompleteSyncRequest>();
    }
    catch (System.Text.Json.JsonException)
    {
        return Results.BadRequest(new ApiError { Error = "Invalid JSON body." });
    }

    request ??= new CompleteSyncRequest();
    request.RemovedIds ??= [];
    if (request.RemovedIds.Count > 100_000)
    {
        return Results.BadRequest(new ApiError { Error = "Too many removed ids." });
    }

    var normalizedIds = new List<string>();
    foreach (var removedId in request.RemovedIds)
    {
        if (!GamePayloadValidator.TryNormalizeId(removedId, out var normalized))
        {
            return Results.BadRequest(new ApiError { Error = "Removed ids must be GUIDs." });
        }

        normalizedIds.Add(normalized);
    }

    var removed = store.CompleteSync(normalizedIds);
    return Results.Ok(new { removed });
});

app.MapFallbackToFile("index.html");

app.Run();

static IResult? AuthorizeSync(HttpRequest request, WashabiOptions options, ServerInfo serverInfo)
{
    var authorization = request.Headers.Authorization.ToString();
    const string prefix = "Bearer ";
    if (!authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
    {
        return Results.Json(new ApiError { Error = "Unauthorized." }, statusCode: 401);
    }

    var providedKey = authorization[prefix.Length..].Trim();
    if (!FixedTimeEquals(providedKey, options.ApiKey))
    {
        return Results.Json(new ApiError { Error = "Unauthorized." }, statusCode: 401);
    }

    var protocolHeader = request.Headers[WashabiProtocol.VersionHeader].ToString();
    if (!int.TryParse(protocolHeader, out var protocolVersion) || protocolVersion != WashabiProtocol.Version)
    {
        return Results.Json(
            new
            {
                error = "Incompatible Washabi sync protocol version.",
                protocolVersion = WashabiProtocol.Version,
                serverVersion = serverInfo.Version
            },
            statusCode: 426);
    }

    return null;
}

static bool FixedTimeEquals(string left, string right)
{
    var leftHash = SHA256.HashData(Encoding.UTF8.GetBytes(left));
    var rightHash = SHA256.HashData(Encoding.UTF8.GetBytes(right));
    return CryptographicOperations.FixedTimeEquals(leftHash, rightHash);
}

public sealed class ServerInfo(string version)
{
    public string Version { get; } = version;
}

public partial class Program
{
}
