# Deploying to Azure (free tier)

Cost: USD 0 with **App Service F1** + **Azure SQL Database free offer**. Create a USD 1 budget alert first
(*Cost Management → Budgets*) and put everything in one resource group so it can be deleted in one click.

## 1. Resources (Azure Portal)

1. Resource group: `rg-payment-reconciler`.
2. **Azure SQL Database** → *Apply free offer* → new server with **Microsoft Entra-only authentication**
   (yourself as admin, no SQL password). Networking: allow Azure services + your client IP.
   Behavior when the free limit is reached: **auto-pause until next month**.
3. **Web App** → Code, .NET 10 (LTS), Linux, new plan **F1 (Free)**. No Application Insights.
4. Web App → *Identity* → *System assigned* → **On**.
5. Web App → *Settings → Environment variables → Connection strings*, name `DefaultConnection`, type `SQLAzure`:

   ```
   Server=tcp:<server>.database.windows.net,1433;Database=<db>;Authentication=Active Directory Default;Encrypt=True;
   ```

   No password: the app signs in with its managed identity.
6. Database → *Query editor* (signed in with your Entra account):

   ```sql
   CREATE USER [<web-app-name>] FROM EXTERNAL PROVIDER;
   ALTER ROLE db_datareader ADD MEMBER [<web-app-name>];
   ALTER ROLE db_datawriter ADD MEMBER [<web-app-name>];
   ALTER ROLE db_ddladmin  ADD MEMBER [<web-app-name>]; -- the app applies EF Core migrations on startup
   ```

## 2. Let GitHub Actions deploy without passwords (OIDC)

Run in **Azure Cloud Shell** (Bash), replacing the first three values:

```bash
RG=rg-payment-reconciler
APP=<web-app-name>
REPO=vtaboadar/payment-reconciler

az identity create -g $RG -n id-github-deploy
PRINCIPAL_ID=$(az identity show -g $RG -n id-github-deploy --query principalId -o tsv)
CLIENT_ID=$(az identity show -g $RG -n id-github-deploy --query clientId -o tsv)

# Trust tokens issued by GitHub for this repo's main branch and its "production" environment
az identity federated-credential create -g $RG --identity-name id-github-deploy -n github-production \
  --issuer https://token.actions.githubusercontent.com \
  --subject repo:$REPO:environment:production \
  --audiences api://AzureADTokenExchange

# Allow it to deploy to this web app only
az role assignment create --assignee-object-id $PRINCIPAL_ID --assignee-principal-type ServicePrincipal \
  --role "Website Contributor" --scope $(az webapp show -g $RG -n $APP --query id -o tsv)

echo "AZURE_CLIENT_ID=$CLIENT_ID"
echo "AZURE_TENANT_ID=$(az account show --query tenantId -o tsv)"
echo "AZURE_SUBSCRIPTION_ID=$(az account show --query id -o tsv)"
```

In GitHub → repo → *Settings → Secrets and variables → Actions*:

- **Secrets**: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` (values printed above).
- **Variables**: `AZURE_WEBAPP_NAME` = your web app name.

Push to `main` (or run the workflow by hand from the *Actions* tab). The pipeline builds, runs the tests,
deploys, and checks `/health`.

## Troubleshooting

| Symptom | Check |
| --- | --- |
| `AADSTS70021: No matching federated identity record` | The subject must be `repo:<owner>/<repo>:environment:production` exactly |
| App returns 500 / won't start | Web App → *Log stream* |
| `Login failed for user '<token-identified principal>'` | Run the `CREATE USER` script with the exact web app name |
| Blazor keeps reconnecting | Web App → *Configuration* → Web sockets **On** |
| First request is slow | Normal on F1: the app sleeps when idle and Azure SQL serverless auto-pauses |
