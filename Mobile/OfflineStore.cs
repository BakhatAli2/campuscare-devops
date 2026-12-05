using CampusCare.Shared;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace CampusCare.Mobile;
public sealed class OfflineStore : IOfflineStore
{
    private const string SessionKey = "campuscare_session";
    private string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(FileSystem.AppDataDirectory, "complaints.db")
    }.ToString();

    public async Task<Session?> Restore()
    {
        var data = await SecureStorage.Default.GetAsync(SessionKey);
        return data is null ? null : JsonSerializer.Deserialize<Session>(data);
    }
    public async Task Save(Session? session)
    {
        if (session is not null)
        {
            await SecureStorage.Default.SetAsync(SessionKey, JsonSerializer.Serialize(session));
            return;
        }
        SecureStorage.Default.Remove(SessionKey);
        await using var db = await Open();
        await using var command = db.CreateCommand();
        command.CommandText = "DELETE FROM TicketCache";
        await command.ExecuteNonQueryAsync();
    }
    public async Task<Ticket[]> Read(Guid student)
    {
        await using var db = await Open();
        await using var command = db.CreateCommand();
        command.CommandText = "SELECT Payload FROM TicketCache WHERE UserId = $id";
        command.Parameters.AddWithValue("$id", student.ToString());
        return await command.ExecuteScalarAsync() is string json ? JsonSerializer.Deserialize<Ticket[]>(json) ?? [] : [];
    }
    public async Task Write(Guid student, Ticket[] tickets)
    {
        await using var db = await Open();
        await using var command = db.CreateCommand();
        command.CommandText = """
            INSERT INTO TicketCache (UserId, Payload) VALUES ($id, $payload)
            ON CONFLICT(UserId) DO UPDATE SET Payload = excluded.Payload
            """;
        command.Parameters.AddWithValue("$id", student.ToString());
        command.Parameters.AddWithValue("$payload", JsonSerializer.Serialize(tickets));
        await command.ExecuteNonQueryAsync();
    }
    private async Task<SqliteConnection> Open()
    {
        var db = new SqliteConnection(ConnectionString);
        try
        {
            await db.OpenAsync();
            await using var command = db.CreateCommand();
            command.CommandText = "CREATE TABLE IF NOT EXISTS TicketCache (UserId TEXT PRIMARY KEY, Payload TEXT NOT NULL)";
            await command.ExecuteNonQueryAsync();
            return db;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }
}
