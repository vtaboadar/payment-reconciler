# Payment Reconciler

Upload a bank statement, let the app propose which open invoice each payment belongs to, approve the matches,
and post them to the ERP.

This is a public, from-scratch version of a problem I solved in production for a company running SAP Business One,
where a reconciliation tool cut the monthly work from 30 to 12 hours. **All code here is new and all data is fictional;**
the ERP is simulated.

**Live demo:** https://YOUR-APP.azurewebsites.net · **API docs:** `/swagger`
*(free tier: the first request after a while may take a few seconds)*

![Review screen](docs/screenshot.png)

## What it does

1. **Import**: each bank exports a different CSV layout. One parser per bank (two fictional banks included,
   one with local formats like `1.250.000,50` and `dd/MM/yyyy`, one with ISO dates) reads only the incoming payments
   and reports bad lines with their line number.
2. **Match**: the amount must be equal; the invoice number in the reference, the customer name and the due date add
   confidence. Ties are never auto-resolved.
3. **Review**: nothing reaches the ERP until a person approves it. High-confidence matches can be approved in bulk;
   unmatched payments can be matched by hand.
4. **Post**: approval sends an incoming payment to the ERP through an `IErpGateway`. The included implementation is
   simulated and logs the payload a real ERP API (e.g. SAP B1 Service Layer `/IncomingPayments`) would receive.

## Stack

ASP.NET Core 10 · Blazor (interactive server) + MudBlazor · Minimal APIs + OpenAPI · EF Core 10 ·
Azure SQL Database · Azure App Service (Linux) · GitHub Actions · xUnit

## Architecture

```
Browser ──► ASP.NET Core app on Azure App Service (F1)
              ├─ Blazor UI (MudBlazor)
              ├─ REST API  /api/*   (+ /swagger, /health)
              └─ ReconciliationService ─► parsers · matcher · IErpGateway (simulated)
                        │
                        ▼ EF Core, Managed Identity (no password)
                   Azure SQL Database (free offer, serverless)

GitHub push to main ─► Actions: build → test → deploy (OIDC login) → /health smoke test
```

- **No secrets in the repo or in config**: the app reaches Azure SQL with its managed identity, and GitHub Actions
  logs in to Azure with OIDC federated credentials.
- EF Core migrations are applied on startup; demo data is seeded on first run.

## Run locally

Without SQL Server (SQLite file):

```bash
cd src/PaymentReconciler
dotnet user-secrets set "Database:Provider" "Sqlite"
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Data Source=reconciler.db"
dotnet run
```

With SQL Server / LocalDB:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\\mssqllocaldb;Database=PaymentReconciler;Trusted_Connection=True"
```

Then open the app, go to **Import statement** and use the sample files linked there
(`src/PaymentReconciler/wwwroot/samples`).

Tests: `dotnet test`

## Deploy

See [docs/DEPLOY.md](docs/DEPLOY.md): free-tier Azure resources, passwordless database access and the GitHub Actions setup.

## What I would add next

Authentication (Microsoft Entra ID) · partial payments · more bank layouts · Excel import · a real ERP gateway behind
a feature flag · Application Insights.
