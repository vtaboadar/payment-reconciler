using PaymentReconciler.Domain;
using PaymentReconciler.Matching;

namespace PaymentReconciler.Tests;

public class MatcherTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private readonly PaymentMatcher _matcher = new();

    private static Invoice Inv(int id, string number, string customer, decimal amount, int dueInDays = 0) =>
        new() { Id = id, Number = number, Customer = customer, Amount = amount, DueDate = Today.AddDays(dueInDays) };

    private static BankTransaction Tx(decimal amount, string reference, string description = "") =>
        new() { Date = Today, Amount = amount, Reference = reference, Description = description };

    [Fact]
    public void Invoice_number_in_reference_is_a_strong_match()
    {
        var best = _matcher.Propose(Tx(100, "PAGO FACT F001-000101"), [Inv(1, "F001-000101", "Ferretería El Tornillo", 100)]);

        Assert.NotNull(best);
        Assert.Equal(1, best.Invoice.Id);
        Assert.True(best.Score >= 80);
    }

    [Fact]
    public void Sequential_part_of_the_number_is_enough()
    {
        var best = _matcher.Propose(Tx(100, "INV 102"), [Inv(1, "F001-000102", "X", 100, dueInDays: 30)]);

        Assert.NotNull(best);
        Assert.Contains("invoice number", best.Reason);
    }

    [Fact]
    public void Different_amount_never_matches()
    {
        Assert.Null(_matcher.Propose(Tx(99, "F001-000101"), [Inv(1, "F001-000101", "X", 100)]));
    }

    [Fact]
    public void Customer_name_ignores_accents_and_case()
    {
        var best = _matcher.Propose(Tx(50, "TRANSF", "TRANSF. RECIBIDA FERRETERIA EL TORNILLO"),
            [Inv(1, "F001-000101", "Ferretería El Tornillo", 50)]);

        Assert.NotNull(best);
        Assert.Contains("customer", best.Reason);
    }

    [Fact]
    public void Tie_between_two_invoices_is_left_for_a_person()
    {
        Invoice[] invoices = [Inv(1, "F001-000103", "Distribuidora Norte", 760, 20), Inv(2, "F001-000105", "Distribuidora Norte", 760, 30)];

        Assert.Null(_matcher.Propose(Tx(760, "PAGO PROVEEDOR", "DISTRIBUIDORA NORTE SA"), invoices));
        Assert.Equal(2, _matcher.Rank(Tx(760, "PAGO PROVEEDOR", "DISTRIBUIDORA NORTE SA"), invoices).Count);
    }

    [Fact]
    public void Due_date_breaks_the_tie()
    {
        Invoice[] invoices = [Inv(1, "F001-000103", "Distribuidora Norte", 760, 0), Inv(2, "F001-000105", "Distribuidora Norte", 760, 30)];

        Assert.Equal(1, _matcher.Propose(Tx(760, "PAGO", "DISTRIBUIDORA NORTE SA"), invoices)?.Invoice.Id);
    }

    [Fact]
    public void Amount_alone_is_not_enough()
    {
        Assert.Null(_matcher.Propose(Tx(415, "SUC. CENTRO", "DEPOSITO EN EFECTIVO"), [Inv(1, "F001-000104", "Panadería San José", 415)]));
    }
}
