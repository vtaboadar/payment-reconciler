using Microsoft.EntityFrameworkCore;
using PaymentReconciler.Domain;

namespace PaymentReconciler.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<StatementImport> StatementImports => Set<StatementImport>();
    public DbSet<BankTransaction> BankTransactions => Set<BankTransaction>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Invoice>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.Property(x => x.Number).HasMaxLength(30);
            e.Property(x => x.Customer).HasMaxLength(120);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.ErpPaymentId).HasMaxLength(40);
        });

        b.Entity<StatementImport>(e =>
        {
            e.Property(x => x.Bank).HasMaxLength(60);
            e.Property(x => x.FileName).HasMaxLength(260);
        });

        b.Entity<BankTransaction>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Reference).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.MatchReason).HasMaxLength(200);
            e.Property(x => x.ReviewedBy).HasMaxLength(100);
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Invoice).WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
