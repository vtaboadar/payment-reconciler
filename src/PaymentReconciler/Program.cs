using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using MudBlazor.Services;
using PaymentReconciler.Api;
using PaymentReconciler.Components;
using PaymentReconciler.Data;
using PaymentReconciler.Erp;
using PaymentReconciler.Matching;
using PaymentReconciler.Parsing;
using PaymentReconciler.Services;

var builder = WebApplication.CreateBuilder(args);

// --- Database -------------------------------------------------------------
// Azure: SQL Server provider + connection string from App Service settings
//        (Authentication=Active Directory Default → Managed Identity, no password).
// Local: same, or Database:Provider=Sqlite to run without SQL Server.
var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not set. See README.");

builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)) o.UseSqlite(connectionString);
    else o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
});

// --- App services ---------------------------------------------------------
builder.Services.AddSingleton<IStatementParser, AndinoBankParser>();
builder.Services.AddSingleton<IStatementParser, GlobalTrustBankParser>();
builder.Services.AddSingleton<StatementParserRegistry>();
builder.Services.AddSingleton<PaymentMatcher>();
builder.Services.AddScoped<IErpGateway, SimulatedErpGateway>();
builder.Services.AddScoped<ReconciliationService>();

builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddMudServices();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

var app = builder.Build();

// --- Schema + demo data ---------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsSqlServer()) await db.Database.MigrateAsync();
    else await db.Database.EnsureCreatedAsync();
    await DemoData.SeedAsync(db);
}

// --- Pipeline -------------------------------------------------------------
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Domain errors from the API become 400 ProblemDetails instead of 500s.
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var isDomain = ex is ReconciliationException or StatementFormatException;
    if (!ctx.Request.Path.StartsWithSegments("/api"))
    {
        ctx.Response.Redirect("/Error");
        return;
    }
    ctx.Response.StatusCode = isDomain ? StatusCodes.Status400BadRequest : StatusCodes.Status500InternalServerError;
    await Results.Problem(
        title: isDomain ? ex!.Message : "Unexpected error",
        statusCode: ctx.Response.StatusCode).ExecuteAsync(ctx);
}));

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapOpenApi();
app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Payment Reconciler API"));
app.MapHealthChecks("/health");
app.MapReconciliationApi();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
