using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PaymentReconciler.Data;
using PaymentReconciler.Domain;
using PaymentReconciler.Parsing;
using PaymentReconciler.Services;

namespace PaymentReconciler.Api;

public record InvoiceDto(int Id, string Number, string Customer, decimal Amount, DateOnly DueDate, string Status, string? ErpPaymentId);
public record TransactionDto(int Id, DateOnly Date, decimal Amount, string Reference, string Description, string Status,
    string? InvoiceNumber, int MatchScore, string? MatchReason);
public record CandidateDto(int InvoiceId, string Number, string Customer, int Score, string Reason);
public record AssignRequest(int InvoiceId);

public static class ApiEndpoints
{
    // No login in the demo: every review is recorded under this name.
    public const string DemoReviewer = "demo-user";

    public static void MapReconciliationApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Reconciliation").DisableAntiforgery();

        api.MapGet("/banks", (StatementParserRegistry r) => r.Banks);

        api.MapGet("/invoices", async (AppDbContext db, InvoiceStatus? status) =>
            await db.Invoices.AsNoTracking()
                .Where(i => status == null || i.Status == status)
                .OrderBy(i => i.DueDate)
                .Select(i => new InvoiceDto(i.Id, i.Number, i.Customer, i.Amount, i.DueDate, i.Status.ToString(), i.ErpPaymentId))
                .ToListAsync());

        api.MapGet("/transactions", async (AppDbContext db, TransactionStatus? status) =>
            await db.BankTransactions.AsNoTracking()
                .Where(t => status == null || t.Status == status)
                .OrderByDescending(t => t.Date)
                .Select(t => new TransactionDto(t.Id, t.Date, t.Amount, t.Reference, t.Description, t.Status.ToString(),
                    t.Invoice != null ? t.Invoice.Number : null, t.MatchScore, t.MatchReason))
                .ToListAsync());

        api.MapPost("/imports", async ([FromForm] string bank, IFormFile file, ReconciliationService svc, CancellationToken ct) =>
        {
            await using var stream = file.OpenReadStream();
            return Results.Ok(await svc.ImportAsync(bank, file.FileName, stream, ct));
        }).WithSummary("Upload a bank statement (CSV) and get match proposals");

        api.MapGet("/transactions/{id:int}/candidates", async (int id, ReconciliationService svc, CancellationToken ct) =>
            (await svc.CandidatesAsync(id, ct))
                .Select(c => new CandidateDto(c.Invoice.Id, c.Invoice.Number, c.Invoice.Customer, c.Score, c.Reason)));

        api.MapPost("/transactions/{id:int}/assign", async (int id, AssignRequest req, ReconciliationService svc, CancellationToken ct) =>
        {
            await svc.AssignAsync(id, req.InvoiceId, ct);
            return Results.NoContent();
        });

        api.MapPost("/transactions/{id:int}/approve", async (int id, ReconciliationService svc, CancellationToken ct) =>
            Results.Ok(new { erpPaymentId = await svc.ApproveAsync(id, DemoReviewer, ct) }))
            .WithSummary("Approve a proposed match and post the payment to the (simulated) ERP");

        api.MapPost("/transactions/{id:int}/reject", async (int id, ReconciliationService svc, CancellationToken ct) =>
        {
            await svc.RejectAsync(id, DemoReviewer, ct);
            return Results.NoContent();
        });
    }
}
