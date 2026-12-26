using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Washabi.Shared;

namespace Washabi.Server;

public sealed class GameStore
{
    private readonly string _dataDir;
    private readonly string _coversDir;
    private readonly string _connectionString;
    private readonly ILogger<GameStore> _logger;

    public GameStore(WashabiOptions options, ILogger<GameStore> logger)
    {
        _logger = logger;
        _dataDir = options.DataDir;
        _coversDir = Path.Combine(_dataDir, "covers");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_dataDir, "washabi.db"),
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public void Initialize()
    {
        Directory.CreateDirectory(_dataDir);
        Directory.CreateDirectory(_coversDir);

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS games (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                description TEXT NOT NULL,
                release_year INTEGER NULL,
                critic_score INTEGER NULL,
                community_score INTEGER NULL,
                date_added TEXT NOT NULL,
                completion_status TEXT NULL,
                thumbnail_version TEXT NULL,
                thumbnail_content_type TEXT NULL
            );
            CREATE TABLE IF NOT EXISTS game_sources (
                game_id TEXT NOT NULL REFERENCES games(id) ON DELETE CASCADE,
                value TEXT NOT NULL,
                PRIMARY KEY (game_id, value)
            );
            CREATE TABLE IF NOT EXISTS game_categories (
                game_id TEXT NOT NULL REFERENCES games(id) ON DELETE CASCADE,
                value TEXT NOT NULL,
                PRIMARY KEY (game_id, value)
            );
            CREATE TABLE IF NOT EXISTS game_store_links (
                game_id TEXT NOT NULL REFERENCES games(id) ON DELETE CASCADE,
                position INTEGER NOT NULL,
                name TEXT NOT NULL,
                url TEXT NOT NULL,
                PRIMARY KEY (game_id, position)
            );
            """;
        command.ExecuteNonQuery();

        EnsureColumn(connection, "games", "community_score", "INTEGER NULL");
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using (var inspect = connection.CreateCommand())
        {
            inspect.CommandText = $"PRAGMA table_info({table});";
            using var reader = inspect.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alter.ExecuteNonQuery();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    public int CountGames()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM games;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public List<GameRecord> GetAllGames()
    {
        using var connection = OpenConnection();
        return ReadAllGames(connection);
    }

    public GameRecord? GetGame(string id)
    {
        using var connection = OpenConnection();
        return ReadAllGames(connection, id).FirstOrDefault();
    }

    private static List<GameRecord> ReadAllGames(SqliteConnection connection, string? onlyId = null)
    {
        var games = new List<GameRecord>();
        var byId = new Dictionary<string, GameRecord>(StringComparer.Ordinal);
        var sources = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var categories = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var links = new Dictionary<string, List<StoreLinkDto>>(StringComparer.Ordinal);

        using (var command = connection.CreateCommand())
        {
            command.CommandText = onlyId == null
                ? """
                  SELECT id, title, description, release_year, critic_score, community_score, date_added,
                         completion_status, thumbnail_version, thumbnail_content_type
                  FROM games ORDER BY id;
                  """
                : """
                  SELECT id, title, description, release_year, critic_score, community_score, date_added,
                         completion_status, thumbnail_version, thumbnail_content_type
                  FROM games WHERE id = $id;
                  """;
            if (onlyId != null)
            {
                command.Parameters.AddWithValue("$id", onlyId);
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.GetString(0);
                var game = new GameRecord
                {
                    Id = id,
                    Title = reader.GetString(1),
                    Description = reader.GetString(2),
                    ReleaseYear = reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    CriticScore = reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    CommunityScore = reader.IsDBNull(5) ? null : reader.GetInt32(5),
                    DateAdded = reader.IsDBNull(6) ? null : reader.GetString(6),
                    CompletionStatus = reader.IsDBNull(7) ? null : reader.GetString(7),
                    ThumbnailVersion = reader.IsDBNull(8) ? null : reader.GetString(8),
                    ThumbnailContentType = reader.IsDBNull(9) ? null : reader.GetString(9)
                };
                games.Add(game);
                byId[id] = game;
            }
        }

        if (games.Count == 0)
        {
            return games;
        }

        foreach (var (table, target, column) in new[]
                 {
                     ("game_sources", sources, "value"),
                     ("game_categories", categories, "value")
                 })
        {
            using var command = connection.CreateCommand();
            command.CommandText = onlyId == null
                ? $"SELECT game_id, {column} FROM {table} ORDER BY game_id, {column};"
                : $"SELECT game_id, {column} FROM {table} WHERE game_id = $id ORDER BY {column};";
            if (onlyId != null)
            {
                command.Parameters.AddWithValue("$id", onlyId);
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var gameId = reader.GetString(0);
                if (!target.TryGetValue(gameId, out var list))
                {
                    list = [];
                    target[gameId] = list;
                }

                list.Add(reader.GetString(1));
            }
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = onlyId == null
                ? "SELECT game_id, name, url FROM game_store_links ORDER BY game_id, position;"
                : "SELECT game_id, name, url FROM game_store_links WHERE game_id = $id ORDER BY position;";
            if (onlyId != null)
            {
                command.Parameters.AddWithValue("$id", onlyId);
            }

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var gameId = reader.GetString(0);
                if (!links.TryGetValue(gameId, out var list))
                {
                    list = [];
                    links[gameId] = list;
                }

                list.Add(new StoreLinkDto { Name = reader.GetString(1), Url = reader.GetString(2) });
            }
        }

        // GameRecord properties are init-only, so rebuild with collections populated.
        var result = new List<GameRecord>(games.Count);
        foreach (var game in games)
        {
            result.Add(new GameRecord
            {
                Id = game.Id,
                Title = game.Title,
                Description = game.Description,
                ReleaseYear = game.ReleaseYear,
                CriticScore = game.CriticScore,
                CommunityScore = game.CommunityScore,
                DateAdded = game.DateAdded,
                CompletionStatus = game.CompletionStatus,
                ThumbnailVersion = game.ThumbnailVersion,
                ThumbnailContentType = game.ThumbnailContentType,
                SourceLibraries = sources.GetValueOrDefault(game.Id) ?? [],
                Categories = categories.GetValueOrDefault(game.Id) ?? [],
                StoreLinks = links.GetValueOrDefault(game.Id) ?? []
            });
        }

        return result;
    }

    public string? GetManifestHash(GameRecord game)
    {
        if (string.IsNullOrWhiteSpace(game.Title) ||
            game.Description == null ||
            string.IsNullOrWhiteSpace(game.DateAdded))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(game.ThumbnailVersion) && !File.Exists(GetCoverPath(game.Id)))
        {
            return null;
        }

        return GameFingerprint.Compute(game.ToMetadata());
    }

    public List<GameManifestEntry> GetManifest()
    {
        var games = GetAllGames();
        return games
            .Select(game => new GameManifestEntry { Id = game.Id, Hash = GetManifestHash(game) })
            .ToList();
    }

    public GameRecord Upsert(string id, GameMetadataDto metadata, byte[]? thumbnailBytes, string? thumbnailContentType)
    {
        var normalized = GameMetadataNormalizer.Normalize(metadata);
        var coverPath = GetCoverPath(id);
        Directory.CreateDirectory(_coversDir);

        string? tempPath = null;
        if (thumbnailBytes != null)
        {
            tempPath = Path.Combine(_coversDir, $"{id}.{Guid.NewGuid():N}.tmp");
            File.WriteAllBytes(tempPath, thumbnailBytes);
        }

        try
        {
            using (var connection = OpenConnection())
            using (var transaction = connection.BeginTransaction())
            {
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = """
                        INSERT INTO games (
                            id, title, description, release_year, critic_score, community_score, date_added,
                            completion_status, thumbnail_version, thumbnail_content_type)
                        VALUES ($id, $title, $description, $releaseYear, $criticScore, $communityScore, $dateAdded,
                            $completionStatus, $thumbnailVersion, $thumbnailContentType)
                        ON CONFLICT(id) DO UPDATE SET
                            title = excluded.title,
                            description = excluded.description,
                            release_year = excluded.release_year,
                            critic_score = excluded.critic_score,
                            community_score = excluded.community_score,
                            date_added = excluded.date_added,
                            completion_status = excluded.completion_status,
                            thumbnail_version = excluded.thumbnail_version,
                            thumbnail_content_type = excluded.thumbnail_content_type;
                        """;
                    command.Parameters.AddWithValue("$id", id);
                    command.Parameters.AddWithValue("$title", normalized.Title);
                    command.Parameters.AddWithValue("$description", normalized.Description);
                    command.Parameters.AddWithValue("$releaseYear", (object?)normalized.ReleaseYear ?? DBNull.Value);
                    command.Parameters.AddWithValue("$criticScore", (object?)normalized.CriticScore ?? DBNull.Value);
                    command.Parameters.AddWithValue("$communityScore", (object?)normalized.CommunityScore ?? DBNull.Value);
                    command.Parameters.AddWithValue("$dateAdded", normalized.DateAdded ?? string.Empty);
                    command.Parameters.AddWithValue("$completionStatus", (object?)normalized.CompletionStatus ?? DBNull.Value);
                    command.Parameters.AddWithValue("$thumbnailVersion", (object?)normalized.ThumbnailVersion ?? DBNull.Value);
                    command.Parameters.AddWithValue(
                        "$thumbnailContentType",
                        thumbnailBytes != null ? (object)(thumbnailContentType ?? "application/octet-stream") : DBNull.Value);
                    command.ExecuteNonQuery();
                }

                DeleteChildRows(connection, transaction, id);

                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "INSERT INTO game_sources (game_id, value) VALUES ($gameId, $value);";
                    var gameIdParam = command.CreateParameter();
                    gameIdParam.ParameterName = "$gameId";
                    gameIdParam.Value = id;
                    command.Parameters.Add(gameIdParam);
                    var valueParam = command.CreateParameter();
                    valueParam.ParameterName = "$value";
                    command.Parameters.Add(valueParam);
                    foreach (var source in normalized.SourceLibraries)
                    {
                        valueParam.Value = source;
                        command.ExecuteNonQuery();
                    }
                }

                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "INSERT INTO game_categories (game_id, value) VALUES ($gameId, $value);";
                    var gameIdParam = command.CreateParameter();
                    gameIdParam.ParameterName = "$gameId";
                    gameIdParam.Value = id;
                    command.Parameters.Add(gameIdParam);
                    var valueParam = command.CreateParameter();
                    valueParam.ParameterName = "$value";
                    command.Parameters.Add(valueParam);
                    foreach (var category in normalized.Categories)
                    {
                        valueParam.Value = category;
                        command.ExecuteNonQuery();
                    }
                }

                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText =
                        "INSERT INTO game_store_links (game_id, position, name, url) VALUES ($gameId, $position, $name, $url);";
                    var gameIdParam = command.CreateParameter();
                    gameIdParam.ParameterName = "$gameId";
                    gameIdParam.Value = id;
                    command.Parameters.Add(gameIdParam);
                    var positionParam = command.CreateParameter();
                    positionParam.ParameterName = "$position";
                    command.Parameters.Add(positionParam);
                    var nameParam = command.CreateParameter();
                    nameParam.ParameterName = "$name";
                    command.Parameters.Add(nameParam);
                    var urlParam = command.CreateParameter();
                    urlParam.ParameterName = "$url";
                    command.Parameters.Add(urlParam);
                    for (var index = 0; index < normalized.StoreLinks.Count; index++)
                    {
                        var link = normalized.StoreLinks[index];
                        positionParam.Value = index;
                        nameParam.Value = link.Name;
                        urlParam.Value = link.Url;
                        command.ExecuteNonQuery();
                    }
                }

                transaction.Commit();
            }

            if (tempPath != null)
            {
                File.Move(tempPath, coverPath, overwrite: true);
                tempPath = null;
            }
            else if (File.Exists(coverPath))
            {
                File.Delete(coverPath);
            }

            return new GameRecord
            {
                Id = id,
                Title = normalized.Title,
                Description = normalized.Description,
                ReleaseYear = normalized.ReleaseYear,
                CriticScore = normalized.CriticScore,
                CommunityScore = normalized.CommunityScore,
                DateAdded = normalized.DateAdded,
                CompletionStatus = normalized.CompletionStatus,
                ThumbnailVersion = normalized.ThumbnailVersion,
                ThumbnailContentType = thumbnailBytes != null ? thumbnailContentType : null,
                SourceLibraries = normalized.SourceLibraries,
                Categories = normalized.Categories,
                StoreLinks = normalized.StoreLinks
            };
        }
        catch
        {
            if (tempPath != null && File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }

    public int CompleteSync(IEnumerable<string> removedIds)
    {
        var ids = removedIds.Distinct(StringComparer.OrdinalIgnoreCase).Select(id => id.ToLowerInvariant()).ToList();
        if (ids.Count == 0)
        {
            return 0;
        }

        var removed = 0;
        using (var connection = OpenConnection())
        using (var transaction = connection.BeginTransaction())
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM games WHERE id = $id;";
            var idParam = command.CreateParameter();
            idParam.ParameterName = "$id";
            command.Parameters.Add(idParam);
            foreach (var id in ids)
            {
                idParam.Value = id;
                removed += command.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        foreach (var id in ids)
        {
            var coverPath = GetCoverPath(id);
            if (File.Exists(coverPath))
            {
                File.Delete(coverPath);
            }
        }

        _logger.LogInformation("Removed {Removed} games during sync completion.", removed);
        return removed;
    }

    private static void DeleteChildRows(SqliteConnection connection, SqliteTransaction transaction, string id)
    {
        foreach (var table in new[] { "game_sources", "game_categories", "game_store_links" })
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"DELETE FROM {table} WHERE game_id = $id;";
            command.Parameters.AddWithValue("$id", id);
            command.ExecuteNonQuery();
        }
    }

    public string GetCoverPath(string id)
    {
        return Path.Combine(_coversDir, $"{id}.bin");
    }
}
