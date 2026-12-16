using Microsoft.EntityFrameworkCore;
using PaymentReconciler.Domain;

namespace PaymentReconciler.Data;

/// <summary>Fictional customers and invoices so the demo works on first run.</summary>
public static class DemoData
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Invoices.AnyAsync(ct)) return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        db.Invoices.AddRange(
            new Invoice { Number = "F001-000101", Customer = "Ferretería El Tornillo", Amount = 1_250_000m, DueDate = today.AddDays(-3) },
            new Invoice { Number = "F001-000102", Customer = "Supermercado La Esquina", Amount = 3_480_500m, DueDate = today.AddDays(-1) },
            new Invoice { Number = "F001-000103", Customer = "Distribuidora Norte", Amount = 760_000m, DueDate = today },
            new Invoice { Number = "F001-000104", Customer = "Panadería San José", Amount = 415_000m, DueDate = today.AddDays(2) },
            new Invoice { Number = "F001-000105", Customer = "Distribuidora Norte", Amount = 760_000m, DueDate = today.AddDays(10) },
            new Invoice { Number = "F001-000106", Customer = "Librería Central", Amount = 98_000m, DueDate = today.AddDays(5) });
        await db.SaveChangesAsync(ct);
    }
}
