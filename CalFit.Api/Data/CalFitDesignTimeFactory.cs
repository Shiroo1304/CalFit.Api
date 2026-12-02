using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
namespace CalFit.Api.Data;

// Schema generation does not need JWT/Groq/USDA keys or a running database.
public sealed class CalFitDesignTimeFactory : IDesignTimeDbContextFactory<CalFitDbContext>
{
    public CalFitDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder().SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddJsonFile("CalFit.Api/appsettings.json", optional: true)
            .AddJsonFile("CalFit.Api/appsettings.Development.json", optional: true)
            .AddUserSecrets<CalFitDesignTimeFactory>(optional: true).AddEnvironmentVariables().Build();
        var connection = configuration.GetConnectionString("CalFitDatabase")
            ?? "Server=localhost;Database=CalFitDB;Integrated Security=True;TrustServerCertificate=True;";
        return new(new DbContextOptionsBuilder<CalFitDbContext>().UseSqlServer(connection).Options);
    }
}
