using Microsoft.EntityFrameworkCore;

internal static class SqliteHostelUpgrade
{
    public static async Task Apply(CampusDb db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS ResidentProfile (
                StudentId TEXT NOT NULL PRIMARY KEY REFERENCES Users(Id) ON DELETE CASCADE,
                Department TEXT NOT NULL, Semester INTEGER NOT NULL, Phone TEXT NOT NULL,
                Guardian TEXT NOT NULL, EmergencyPhone TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS ResidencePass (
                Id TEXT NOT NULL PRIMARY KEY, StudentId TEXT NOT NULL REFERENCES Users(Id) ON DELETE RESTRICT,
                HostelId TEXT NOT NULL REFERENCES Hostel(Id) ON DELETE RESTRICT,
                Kind TEXT NOT NULL, Details TEXT NOT NULL, Contact TEXT NOT NULL,
                Start TEXT NOT NULL, End TEXT NOT NULL, Status TEXT NOT NULL, Decision TEXT NULL,
                CreatedAt TEXT NOT NULL, EntryAt TEXT NULL, ExitAt TEXT NULL
            );
            CREATE TABLE IF NOT EXISTS RoomLog (
                Id TEXT NOT NULL PRIMARY KEY, RoomId TEXT NOT NULL REFERENCES ResidenceRoom(Id) ON DELETE RESTRICT,
                DestinationId TEXT NULL REFERENCES ResidenceRoom(Id) ON DELETE RESTRICT,
                AllocationId TEXT NULL REFERENCES Allocation(Id) ON DELETE RESTRICT,
                ActorId TEXT NOT NULL REFERENCES Users(Id) ON DELETE RESTRICT,
                Event TEXT NOT NULL, Notes TEXT NOT NULL, At TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_ResidencePass_HostelId ON ResidencePass(HostelId);
            CREATE INDEX IF NOT EXISTS IX_ResidencePass_StudentId ON ResidencePass(StudentId);
            CREATE INDEX IF NOT EXISTS IX_RoomLog_RoomId ON RoomLog(RoomId);
            CREATE INDEX IF NOT EXISTS IX_RoomLog_DestinationId ON RoomLog(DestinationId);
            CREATE INDEX IF NOT EXISTS IX_RoomLog_AllocationId ON RoomLog(AllocationId);
            CREATE INDEX IF NOT EXISTS IX_RoomLog_ActorId ON RoomLog(ActorId);
            """);
        foreach (var (table, column, statement) in new[]
        {
            ("Hostel", "ResidenceType", "ALTER TABLE Hostel ADD COLUMN ResidenceType TEXT NOT NULL DEFAULT 'General'"),
            ("Hostel", "Policy", "ALTER TABLE Hostel ADD COLUMN Policy TEXT NOT NULL DEFAULT ''"),
            ("ResidenceRoom", "Building", "ALTER TABLE ResidenceRoom ADD COLUMN Building TEXT NOT NULL DEFAULT ''"),
            ("ResidenceRoom", "Floor", "ALTER TABLE ResidenceRoom ADD COLUMN Floor TEXT NOT NULL DEFAULT ''"),
            ("ResidenceRoom", "RoomType", "ALTER TABLE ResidenceRoom ADD COLUMN RoomType TEXT NOT NULL DEFAULT ''")
        })
        {
            var present = await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS Value FROM pragma_table_info({table}) WHERE name = {column}")
                .SingleAsync();
            if (present == 0) await db.Database.ExecuteSqlRawAsync(statement);
        }
        await transaction.CommitAsync();
    }
}
