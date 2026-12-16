using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PaymentReconciler.Data;

/// <summary>Used only by `dotnet ef migrations add`; migrations target SQL Server / Azure SQL.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=PaymentReconciler;Trusted_Connection=True")
            .Options);
}
