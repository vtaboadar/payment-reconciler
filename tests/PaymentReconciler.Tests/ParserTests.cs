using PaymentReconciler.Parsing;

namespace PaymentReconciler.Tests;

public class ParserTests
{
    [Fact]
    public void Andino_reads_only_credits_with_local_number_format()
    {
        const string csv = """
            Fecha;Concepto;Referencia;Débito;Crédito
            15/12/2026;TRANSF. RECIBIDA;PAGO FACT F001-000101;;1.250.000,50
            15/12/2026;COMISION;CARGO;35.000;
            """;

        var lines = new AndinoBankParser().Parse(new StringReader(csv));

        var line = Assert.Single(lines);
        Assert.Equal(new DateOnly(2026, 12, 15), line.Date);
        Assert.Equal(1_250_000.50m, line.Amount);
        Assert.Equal("PAGO FACT F001-000101", line.Reference);
    }

    [Fact]
    public void GlobalTrust_handles_quoted_commas_and_skips_debits()
    {
        const string csv = """
            date,description,reference,amount
            2026-12-16,"Wire from La Esquina, SRL",INV 000102,3480500.00
            2026-12-16,"Card fees",FEE,-12000.00
            """;

        var lines = new GlobalTrustBankParser().Parse(new StringReader(csv));

        var line = Assert.Single(lines);
        Assert.Equal("Wire from La Esquina, SRL", line.Description);
        Assert.Equal(3_480_500m, line.Amount);
    }

    [Fact]
    public void Wrong_layout_gives_a_clear_error()
    {
        const string csv = "date,description,reference,amount\n2026-12-16,x,y,10";

        var ex = Assert.Throws<StatementFormatException>(() => new AndinoBankParser().Parse(new StringReader(csv)));
        Assert.Contains("right bank", ex.Message);
    }

    [Fact]
    public void Bad_date_reports_the_line_number()
    {
        const string csv = "Fecha;Concepto;Referencia;Débito;Crédito\n2026-12-15;x;y;;10";

        var ex = Assert.Throws<StatementFormatException>(() => new AndinoBankParser().Parse(new StringReader(csv)));
        Assert.StartsWith("Line 2", ex.Message);
    }
}
