using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Selytrix.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for `dotnet ef` tooling. The runtime configuration lives in
/// Selytrix.Core/Program.cs; this factory only exists for migration generation.
/// </summary>
public sealed class SelytrixDbContextFactory : IDesignTimeDbContextFactory<SelytrixDbContext>
{
    public SelytrixDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SelytrixDbContext>()
            .UseSqlite("Data Source=selytrix-design.db")
            .Options;
        return new SelytrixDbContext(options);
    }
}
