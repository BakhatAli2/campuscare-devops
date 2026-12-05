using Microsoft.EntityFrameworkCore;

internal static class SqliteFinanceUpgrade
{
    // EnsureCreated does not add tables to an existing SQLite demo database.
    public static async Task Apply(CampusDb db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS FeeStructure (
                Id TEXT NOT NULL PRIMARY KEY, Name TEXT NOT NULL, Amount TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS FeeInvoice (
                Id TEXT NOT NULL PRIMARY KEY, StudentId TEXT NOT NULL REFERENCES Users(Id) ON DELETE RESTRICT,
                FeeStructureId TEXT NOT NULL REFERENCES FeeStructure(Id) ON DELETE RESTRICT,
                FeeName TEXT NOT NULL, Period TEXT NOT NULL, Due TEXT NOT NULL, Amount TEXT NOT NULL,
                Discount TEXT NOT NULL, Fine TEXT NOT NULL, Collected TEXT NOT NULL, Version INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS FeePayment (
                Id TEXT NOT NULL PRIMARY KEY, FeeInvoiceId TEXT NOT NULL REFERENCES FeeInvoice(Id) ON DELETE CASCADE,
                Reference TEXT NOT NULL, Method TEXT NOT NULL, Amount TEXT NOT NULL, Status TEXT NOT NULL,
                Submitted TEXT NOT NULL, ReviewedBy TEXT NULL REFERENCES Users(Id) ON DELETE RESTRICT,
                ReviewedAt TEXT NULL, Notes TEXT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_FeeStructure_Name ON FeeStructure(Name);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_FeeInvoice_StudentId_FeeStructureId_Period ON FeeInvoice(StudentId, FeeStructureId, Period);
            CREATE INDEX IF NOT EXISTS IX_FeeInvoice_FeeStructureId ON FeeInvoice(FeeStructureId);
            CREATE INDEX IF NOT EXISTS IX_FeePayment_FeeInvoiceId ON FeePayment(FeeInvoiceId);
            CREATE UNIQUE INDEX IF NOT EXISTS IX_FeePayment_Reference ON FeePayment(Reference);
            CREATE INDEX IF NOT EXISTS IX_FeePayment_ReviewedBy ON FeePayment(ReviewedBy);
            """);
        await transaction.CommitAsync();
    }
}
