using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

public sealed class DesignFactory : IDesignTimeDbContextFactory<CampusDb>
{
    public CampusDb CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Campus")
            ?? "Host=localhost;Database=campuscare;Username=campuscare";
        return new CampusDb(new DbContextOptionsBuilder<CampusDb>().UseNpgsql(connection).Options);
    }
}
