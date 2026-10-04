using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SodaL_coursework.Data;

// EF tooling must not execute Program.cs and its Identity data initialization.
public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("SODAL_EF_CONNECTION")
            ?? "Host=127.0.0.1;Port=1;Database=sodal_design_only;Username=design_only;Timeout=1";
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connection).Options);
    }
}
