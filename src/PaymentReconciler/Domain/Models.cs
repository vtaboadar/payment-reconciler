namespace PaymentReconciler.Domain;

public enum InvoiceStatus { Open, Paid }

public enum TransactionStatus { Unmatched, Proposed, Approved, Rejected }

/// <summary>An open receivable, as it would come from the ERP.</summary>
public class Invoice
{
    public int Id { get; set; }
    public required string Number { get; set; }
    public required string Customer { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Open;
    public string? ErpPaymentId { get; set; }
}

/// <summary>One uploaded bank statement file.</summary>
public class StatementImport
{
    public int Id { get; set; }
    public required string Bank { get; set; }
    public required string FileName { get; set; }
    public DateTime ImportedAtUtc { get; set; } = DateTime.UtcNow;
    public List<BankTransaction> Transactions { get; set; } = [];
}

/// <summary>A credit line read from a bank statement.</summary>
public class BankTransaction
{
    public int Id { get; set; }
    public int StatementImportId { get; set; }
    public StatementImport? StatementImport { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public required string Reference { get; set; }
    public required string Description { get; set; }
    public TransactionStatus Status { get; set; } = TransactionStatus.Unmatched;
    public int? InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }
    public int MatchScore { get; set; }
    public string? MatchReason { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
