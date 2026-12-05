using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class ArchitectureTests
{
    [Fact]
    public void PostgreSqlMigrationIsInDataAssemblyAndMatchesTheModel()
    {
        using var db = new DesignFactory().CreateDbContext([]);
        Assert.Contains(db.Database.GetMigrations(), name => name.EndsWith("_ResidenceOperations", StringComparison.Ordinal));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void BusinessAssemblyUsesNoEntityFrameworkDependency()
    {
        Assert.DoesNotContain(typeof(CampusService).Assembly.GetReferencedAssemblies(),
            reference => reference.Name?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true);
        Assert.Contains(typeof(CampusRepository).GetInterfaces(), contract => contract == typeof(ICampusRepository));
    }
}
