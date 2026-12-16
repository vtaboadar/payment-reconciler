using System.Text.Json;
using PaymentReconciler.Domain;

namespace PaymentReconciler.Erp;

/// <summary>
/// Boundary to the ERP. In a real deployment this would call the ERP's API
/// (for example SAP Business One Service Layer: POST /IncomingPayments).
/// </summary>
public interface IErpGateway
{
    Task<string> PostIncomingPaymentAsync(Invoice invoice, BankTransaction tx, CancellationToken ct = default);
}

/// <summary>Simulated ERP: logs the payload it would send and returns a fake document id.</summary>
public class SimulatedErpGateway(ILogger<SimulatedErpGateway> logger) : IErpGateway
{
    public Task<string> PostIncomingPaymentAsync(Invoice invoice, BankTransaction tx, CancellationToken ct = default)
    {
        var payload = new
        {
            CardName = invoice.Customer,
            DocDate = tx.Date,
            TransferSum = tx.Amount,
            TransferReference = tx.Reference,
            Invoices = new[] { new { DocNum = invoice.Number, SumApplied = tx.Amount } }
        };
        var docId = $"SIM-{DateTime.UtcNow:yyyyMMddHHmmss}-{tx.Id}";
        logger.LogInformation("[Simulated ERP] Incoming payment {DocId}: {Payload}", docId, JsonSerializer.Serialize(payload));
        return Task.FromResult(docId);
    }
}
