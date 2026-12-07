# Importing Files Demo API + Angular UI

This is a demo application consisting of an ASP.NET Core API and an Angular UI for uploading files and importing their contents into a SQL Server database. It also includes a development-only endpoint for importing a file from a server-side path.

![Import of a file](08_import_file.png)

![Bulk Import of a file](08_import_file_bulk.png)

![Swagger Import from Path](03_swagger_import_from_path.png)

![Swagger API](02_swagger.png)

![Result in SQL database](04_result_in_sql_db.png)

![Postman test](05_postman_test.png)


Brief instructions to run the solution (server + client) and how to expose Swagger.

## Prerequisites
- .NET 10 SDK installed
- Node.js and npm
- (Optional) Trust the .NET dev certificate for HTTPS: `dotnet dev-certs https --trust`
- For running with Aspire: Docker Desktop (runs the local SQL Server container)
- For deploying to Azure: [Azure Developer CLI (azd)](https://aka.ms/azd-install) and an Azure subscription

> See [Running with .NET Aspire](#running-with-net-aspire-local-azure-like-environment) and [Deploying to Azure](#deploying-to-azure-azd--bicep) at the end of this file.

## Run the API (server)
1. From the solution root you can run the server project directly:
   - dotnet restore
   - dotnet build
   - dotnet run --project ImportingFilesDemoAPIAngularUI.Server
   or open the solution in Visual Studio and start the Server profile.

2. Default dev ports used by this project (check ImportingFilesDemoAPIAngularUI.Server/Properties/launchSettings.json):
   - HTTPS API port: https://localhost:7161
   - HTTP API port: http://localhost:5109

## Run the client (Angular SPA)
1. Change to the client folder and install dependencies:
   - cd importingfilesdemoapiangularui.client
   - npm install

2. Start the dev server (on Windows `npm start` will run the appropriate script):
   - npm start

3. The SPA dev server runs on port 63874 by default: https://localhost:63874

## Accessing Swagger
- API Swagger UI (served by the API project):
  - https://localhost:7161/swagger

- To access Swagger through the SPA dev server (so the URL is https://localhost:63874/swagger) make sure the client dev server proxies `/swagger` and the OpenAPI JSON (`/openapi`) to the API. This project includes `src/proxy.conf.js` and the client package.json start scripts already reference the proxy, but verify:
  - importingfilesdemoapiangularui.client/src/proxy.conf.js contains `/swagger` and `/openapi` in its context array
  - importingfilesdemoapiangularui.client/package.json start scripts include `--proxy-config src/proxy.conf.js`
  - restart the SPA dev server after changes

## Adding or enabling Swagger in the API project
1. Add the package (if not present):
   - Microsoft.AspNetCore.OpenApi (use a version that targets .NET 10)

2. Register OpenAPI services and middleware in Program.cs:

```csharp
// Register the OpenAPI generator
builder.Services.AddOpenApi();

// Map and expose the OpenAPI document and Swagger UI (example below shows always-on; remove the `if` check to expose in non-development)
app.MapOpenApi();
app.UseSwaggerUI(options =>
{
	options.SwaggerEndpoint("/openapi/v1.json", "ImportingFilesDemoAPIAngularUI v1");
	options.RoutePrefix = "swagger";
});
```

3. Notes:
   - By default the template in this repo registers MapOpenApi() and UseSwaggerUI(...) only when the environment is Development. If you want Swagger available in other environments, move those calls out of the `if (app.Environment.IsDevelopment())` block.
   - The OpenAPI generator used by the ASP.NET templates exposes the document at `/openapi/v1.json` and the UI at `/swagger`.

## Troubleshooting
- If navigating to `https://localhost:63874/swagger` shows the Angular router error (NG04002), your SPA dev server is not proxying that path and is serving index.html instead. Restart the client dev server with the proxy enabled and confirm proxy.conf.js includes `/swagger` and `/openapi`.
- If the browser blocks requests due to certificate issues, either trust the dev certificate (see prerequisites) or set `secure: false` in the proxy config for local development (the client proxy file in this repo already uses `secure: false`).

## Database Setup

### Create the Phones database
Before running the API for the first time, create the Phones database in SQL Server.

**Option 1: Using SQL Server Management Studio (SSMS)**
1. Connect to your SQL Server instance
2. Right-click **Databases** → **New Database**
3. Name: `Phones`
4. Click **OK**

**Option 2: Using T-SQL**
```sql
CREATE DATABASE Phones;
```

**Option 3: Using sqlcmd (command line)**
```powershell
sqlcmd -S localhost -Q "CREATE DATABASE Phones;"
```

### Connection String Configuration
The API reads the connection string from `ImportingFilesDemoAPIAngularUI.Server/appsettings.Development.json`:

```json
{
  "ConnectionStrings": {
    "Phones": "Server=localhost;Database=Phones;Integrated Security=true;TrustServerCertificate=true"
  }
}
```

**Modify the connection string if:**
- SQL Server is on a different machine: Change `localhost` to server name/IP
- Using SQL Authentication: Replace `Trusted_Connection=True;` with `User Id=sa;Password=YourPassword;`
- Database is named differently: Change `Phones` to your database name

The API will automatically create the `dbo.FileImports` table on first use (no manual schema creation needed).

---

## Using the File Import API

### Endpoint 1: POST /api/import/file (file upload)
Imports a file by uploading its contents. This is the standard way and works from any client.

**Large file uploads:** The API is configured to accept multipart uploads up to **5 GB**, including files larger than the previous 100 MB endpoint limit. The 5 GB limit provides headroom for multipart request overhead when uploading a 4 GB file. Large uploads require sufficient temporary disk space on the API server and may take considerable time to complete.

When using the Angular development UI, restart the ASP.NET Core and Angular development servers after changing upload-limit configuration. Any reverse proxy or hosting service in front of the API must also allow request bodies of at least 5 GB and use suitable request timeouts.

**Parameters (what to fill in Swagger):**
- **file** — Select the actual file from your computer (click the file input box)
- **sourceType** — File category, e.g., `Parking`, `Driving`
- **createdBy** — Username (defaults to `system`)

**Example curl:**
```bash
curl -k -X POST "https://localhost:7161/api/import/file" \
  -F "file=@Parking_Violations_Issued_-_Fiscal_Year_2026_20260918_small.csv" \
  -F "sourceType=Parking" \
  -F "createdBy=system"
```

**Example curl for a large file using the bulk import endpoint (PowerShell):**
```powershell
curl.exe -k -X POST "https://localhost:7161/api/import/file-bulk" `
  -F "file=@C:\Repos\ImportingFilesDemoAPIAngularUI\Parking_Violations_Issued_-_Fiscal_Year_2026_20260918 big.csv" `
  -F "sourceType=Parking" `
  -F "createdBy=system"
```

Use `curl.exe` rather than the PowerShell `curl` alias. The `file` form value must include `@` before the full file path.

### Parallel bulk import UI calls
The **Parallel Bulk Import** page makes two separate API calls:

1. When the page opens, it calls `GET /api/import/parallel-capacity` to get the server's processor count and CPU-based maximum concurrent worker count. This endpoint does not start an import. Example response:
   ```json
   {
	 "processorCount": 8,
	 "maxConcurrentWorkers": 8
   }
   ```
2. When you select a file and submit the form, it calls `POST /api/import/file-bulk-parallel` with the file, `sourceType`, and `createdBy`. The import response contains the imported row count, filename, and API execution time; it does not include CPU or worker information.

The displayed worker count is the configured maximum based on the API server's processor count. The number of concurrent workers actually active during a particular import can be lower.

**Example Swagger usage:**
1. Open https://localhost:7161/swagger
2. Find **POST /api/import/file**
3. Click **"Try it out"**
4. Click the blue file input box — opens a system file picker dialog
   - Browse and select your CSV file
5. Enter `Parking` in **sourceType** field
6. Enter `system` in **createdBy** field
7. Click **"Execute"**

---

### Endpoint 2: POST /api/import/from-path (local file path)
**Development/testing only** — Reads directly from a file path on the server. Simpler for local testing since you don't need to upload.

**Parameters:**
- **filePath** — Full file path on the server
  - Windows: `C:\Repos\ImportingFilesDemoAPIAngularUI\Parking_Violations_Issued_-_Fiscal_Year_2026_20260918 small.csv`
  - Linux/Mac: `/home/user/data/parking.csv`
- **sourceType** — File category, e.g., `Parking`, `Driving`
- **createdBy** — Username (defaults to `system`)

**Example curl (Windows):**
```powershell
curl -k -X POST "https://localhost:7161/api/import/from-path" `
  -F "filePath=C:\Repos\ImportingFilesDemoAPIAngularUI\Parking_Violations_Issued_-_Fiscal_Year_2026_20260918 small.csv" `
  -F "sourceType=Parking" `
  -F "createdBy=system"
```

**Example Swagger usage:**
1. Open https://localhost:7161/swagger
2. Find **POST /api/import/from-path**
3. Click **"Try it out"**
4. Fill in **filePath** with the full path: `C:\Repos\...\your_file.csv`
5. Fill in **sourceType**: `Parking`
6. Fill in **createdBy**: `system`
7. Click **"Execute"**

**WARNING:** This endpoint is for development only and should not be used in production, as it allows direct file system access from clients.

---

### Response
Both endpoints return:
```json
{
  "imported": 150,
  "file": "Parking_Violations_small.csv"
}
```

Or on error:
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Import failed",
  "status": 400,
  "detail": "File not found: C:\\path\\to\\file.csv"
}
```

---

## Testing the Import Endpoints

### Quick Test with curl (from PowerShell)
```powershell
# Test /api/import/from-path (simpler for testing)
curl -k -X POST "https://localhost:7161/api/import/from-path" `
  -F "filePath=C:\Repos\ImportingFilesDemoAPIAngularUI\Parking_Violations_Issued_-_Fiscal_Year_2026_20260918 small.csv" `
  -F "sourceType=Parking" `
  -F "createdBy=system"
```

Expected response:
```json
{
  "imported": 1234,
  "file": "Parking_Violations_Issued_-_Fiscal_Year_2026_20260918 small.csv"
}
```

### Verify data was imported
Open SQL Server Management Studio (SSMS) and query the imported data:
```sql
USE Phones;
SELECT TOP 10 * FROM dbo.FileImports;
```

You should see columns: `Id`, `SourceType`, `LineNumber`, `RawLine`, `FileName`, `CreatedBy`, `CreatedAt`

---

## Troubleshooting

- **"Cannot open database"** — Make sure the Phones database exists. Create it with the SQL script above.
- **"Login failed for user"** — Check the connection string and SQL Server authentication settings.
- **"File not found"** — When using `/api/import/from-path`, verify the file path exists and is accessible from the server.
- **"The file field is required"** — When using `/api/import/file`, make sure you actually selected a file in Swagger (don't just type a path).

---

## Running with .NET Aspire (local Azure-like environment)

[.NET Aspire](https://aspire.dev) runs the whole app locally from a single F5: the API, the Angular UI, and a SQL Server container that stands in for Azure SQL. It also provides a dashboard with logs, traces and environment variables for each service. The same model is later used to deploy to Azure.

This repo uses **Aspire 17.0.1**.

### Projects added by Aspire

| Project | Type | Purpose |
|---|---|---|
| `ImportingFilesDemoAPIAngularUI.AppHost` | Console app (startup project) | Orchestrator: describes and starts SQL, the API and the Angular UI. Used only for local runs and deployment; not deployed itself. |
| `ImportingFilesDemoAPIAngularUI.ServiceDefaults` | Class library | Shared setup referenced by the API: OpenTelemetry, health checks (`/health`, `/alive`), service discovery, HTTP resilience. Compiled into the API. |

### Step 1: Add Aspire to the solution (Visual Studio 2026)
1. In Visual Studio Installer, make sure the **ASP.NET and web development** workload is installed (it includes the Aspire templates).
   If the templates are missing, run once: `dotnet new install Aspire.ProjectTemplates`
2. In Solution Explorer, right-click **ImportingFilesDemoAPIAngularUI.Server** → **Add** → **.NET Aspire Orchestrator Support...**
3. This creates the AppHost and ServiceDefaults projects, adds them to the solution, adds the project references, and adds two lines to `Server/Program.cs`:
   ```csharp
   builder.AddServiceDefaults();   // after WebApplication.CreateBuilder(args)
   app.MapDefaultEndpoints();      // after builder.Build()
   ```

### Step 2: Fix the generated AppHost code (Aspire 17)
The template generates `builder.AddProject<Projects.ImportingFilesDemoAPIAngularUI_Server>(...)`, which fails to compile with:

> The type or namespace name 'ImportingFilesDemoAPIAngularUI_Server' does not exist in the namespace 'Projects'

In Aspire 17 the AppHost is a normal `Microsoft.NET.Sdk` project and no longer generates `Projects.*` classes. Use `AddDotnetProject` with the project path instead (see Step 4). `AddProject("name", path)` also compiles but is marked obsolete.

### Step 3: Add NuGet packages to the AppHost
Use the same version as `Aspire.Hosting.AppHost` (17.0.1):
- `Aspire.Hosting.Azure.Sql`: Azure SQL (runs as a container locally)
- `Aspire.Hosting.JavaScript`: runs the Angular dev server

### Step 4: Configure `AppHost.cs`
```csharp
var builder = DistributedApplication.CreateBuilder(args);

// Azure SQL: a SQL Server Docker container locally, a real Azure SQL Database when deployed
var sql = builder.AddAzureSqlServer("sql")
    .RunAsContainer(c => c.WithDataVolume().WithLifetime(ContainerLifetime.Persistent));

var phonesDB = sql.AddDatabase("Phones");   // name must match GetConnectionString("Phones")

var server = builder.AddDotnetProject("server", @"..\ImportingFilesDemoAPIAngularUI.Server\ImportingFilesDemoAPIAngularUI.Server.csproj")
    .WithReference(phonesDB)          // injects ConnectionStrings__Phones into the API
    .WaitFor(phonesDB)                // API starts after SQL is ready
    .WithExternalHttpEndpoints();     // public URL in Azure Container Apps

// Angular dev server (ng serve) runs only locally.
// When published/deployed, the Server project builds Angular into wwwroot and serves the UI itself.
if (builder.ExecutionContext.IsRunMode)
{
    builder.AddJavaScriptApp("client", @"..\importingfilesdemoapiangularui.client", "start")
        .WithHttpsEndpoint(port: 63874, isProxied: false)   // port is fixed in package.json
        .WithUrlForEndpoint("https", url => url.DisplayText = "Open UI")
        .WithEnvironment("ASPNETCORE_URLS", server.GetEndpoint("https"))  // used by src/proxy.conf.js
        .WithReference(server)
        .WaitFor(server);
}

builder.Build().Run();
```

Notes:
- `WithReference(phonesDB)` overrides the `Phones` connection string from `appsettings.Development.json`, so `ImportService` needs no code changes. Aspire generates the SQL `sa` password and stores it in the AppHost's user secrets.
- `AddJavaScriptApp` takes the **folder** that contains `package.json` (not the `.esproj`) and the npm script name (`start`). Use the real lowercase folder name; paths are case-sensitive on Linux.
- `ASPNETCORE_URLS` tells the Angular proxy (`src/proxy.conf.js`) where the API is running.

### Step 5: Disable SpaProxy
Otherwise the API also starts `npm start` and the two Angular instances fight over port 63874. In `ImportingFilesDemoAPIAngularUI.Server/Properties/launchSettings.json`, remove (or comment out) this line in both profiles:
```json
"ASPNETCORE_HOSTINGSTARTUPASSEMBLIES": "Microsoft.AspNetCore.SpaProxy"
```

### Step 6: Run
1. Start Docker Desktop.
2. Set **ImportingFilesDemoAPIAngularUI.AppHost** as the startup project and press **F5** (or `dotnet run --project ImportingFilesDemoAPIAngularUI.AppHost`).
3. The Aspire dashboard opens and shows `sql`, `Phones`, `server` and `client`.

| What | URL |
|---|---|
| Angular UI | https://localhost:63874 (**Open UI** link on the `client` row) |
| Swagger | https://localhost:7161/swagger |

`https://localhost:7161/` returns 404 in development. That is expected: with SpaProxy disabled, the API only serves the UI from `wwwroot` after a publish. Use the `client` link for the UI.

The SQL container starts with an empty `Phones` database; the API creates `dbo.FileImports` on first use. To connect with SSMS, copy the connection string from the `Phones` resource in the dashboard.

---

## Deploying to Azure (azd + Bicep)

The app is deployed with the **Azure Developer CLI (azd)**, which reads the AppHost and deploys:

| Azure resource | Purpose |
|---|---|
| Resource group `rgSergeTest` | Holds everything; delete it to tear the app down |
| Azure Container Apps environment (consumption) | Hosts the API, which also serves the built Angular UI, plus the Aspire dashboard |
| Azure Container Registry (Basic) | Stores the API container image |
| Log Analytics workspace | Logs from the container apps |
| Azure SQL server + `Phones` database (serverless, free offer) | Database |
| User-assigned managed identities | The API connects to SQL with Microsoft Entra ID, so no password is stored |

### Do I need to write `.bicep` or `.yml` files?
No. The AppHost **is** the infrastructure definition, and azd generates Bicep from it at deploy time. Exporting the Bicep to the repo (`azd infra gen`) is optional but useful when you want to:
- review exactly what will be created (for example, for IT or security review)
- keep the infrastructure in source control as IaC
- customize names, SKUs, tags or networking (for example, a fixed resource group name)

This repo has the Bicep exported, with a fixed resource group name.

### Option A: Deploy without exported Bicep (AppHost only)
Use this when you start from a project that has only the AppHost and no `infra/` folder. azd generates the Bicep in memory on each deploy and never writes it to disk.

1. **Log in**
   ```powershell
   azd auth login
   ```
2. **Initialize** from the repo root:
   ```powershell
   azd init --from-code -e SergeTest
   ```
   - azd detects the AppHost and creates **`azure.yaml`**, a small required file that points azd to the AppHost, plus a git-ignored `.azure/` folder. This is the only file you need; there is no `infra/` folder and no Bicep to write.
   - Without `-e`, azd asks for an environment name interactively.
3. **Provision and deploy**
   ```powershell
   azd up
   ```
   - Pick the subscription and region.
   - azd builds the API container (the Angular UI is built into it), creates all resources from the AppHost model, and prints the app URL.
4. **Test** the app at the printed URL.
5. **Tear down** when done:
   ```powershell
   azd down --purge
   ```

Differences from the exported-Bicep setup:
- **Resource group name:** azd names it `rg-<environmentName>`, for example `rg-SergeTest`. To get a custom name such as `rgSergeTest`, you need the exported Bicep (Option B).
- **No customization:** SKUs, names, tags and `minReplicas` come from Aspire defaults. Change them in `AppHost.cs` or export the Bicep.
- **Changes to `AppHost.cs` apply automatically** on the next `azd up` or `azd provision`, because nothing is exported that could get out of sync.
- You can switch to Option B at any time by running `azd infra gen`.

### Option B: Deploy with exported Bicep (this repo)
The steps below describe how `infra/` was generated and customized.

### How the Bicep was created
Run from the repo root:
```powershell
azd init --from-code -e sergetest   # detects the AppHost, creates azure.yaml and .azure/ (git-ignored)
azd infra gen                       # writes the Bicep files to infra/
```

Generated files:

| File | Contents |
|---|---|
| `azure.yaml` | Tells azd that the app is defined by the AppHost project |
| `infra/main.bicep` | Subscription-level entry point: creates the resource group and calls the modules |
| `infra/main.parameters.json` | Parameter values that azd fills in from the environment (`AZURE_ENV_NAME`, `AZURE_LOCATION`, `AZURE_RESOURCE_GROUP`) |
| `infra/resources.bicep` | Managed identity, Container Registry, Log Analytics, Container Apps environment |
| `infra/sql/sql.module.bicep` | Azure SQL server, firewall rule for Azure services, `Phones` database |
| `infra/sql-roles/sql-roles.module.bicep` | Adds the API's managed identity as a SQL user (`db_owner`) |
| `ImportingFilesDemoAPIAngularUI.AppHost/infra/server.tmpl.yaml` | Container App definition for the API |
| `next-steps.md` | azd's guidance notes |

### Customization: fixed resource group name
By default azd names the resource group `rg-<environmentName>`. To put everything in `rgSergeTest`, the generated files were changed as follows.

`infra/main.bicep`:
```bicep
param resourceGroupName string = 'rgSergeTest'

resource rg 'Microsoft.Resources/resourceGroups@2022-09-01' = {
  name: resourceGroupName
  ...
}
```

`infra/main.parameters.json`:
```json
"resourceGroupName": {
  "value": "${AZURE_RESOURCE_GROUP=rgSergeTest}"
}
```

And the azd environment value:
```powershell
azd env set AZURE_RESOURCE_GROUP rgSergeTest
```

> **Important:** re-running `azd infra gen` (for example, after changing `AppHost.cs`) overwrites `infra/`, including this customization. Re-apply it afterwards, or make small changes directly in the Bicep instead of regenerating.

### Deploy
```powershell
azd auth login
azd up          # asks for the subscription and region, then provisions rgSergeTest and deploys the app
```
At the end azd prints the app URL. The Angular UI is served at `/`. Swagger is only enabled in Development, so it is not available in Azure.

The API creates `dbo.FileImports` on first use, and the managed identity has `db_owner` rights, so no manual SQL setup is needed.

> Use an Azure subscription approved by court IT, and do not upload real court records or personal data to a test environment unless policy allows it.

### Day-to-day commands

| Task | Command |
|---|---|
| Redeploy code only | `azd deploy` |
| Re-apply infrastructure changes (Bicep) | `azd provision` |
| Show environment values | `azd env get-values` |
| Create a GitHub Actions pipeline (`.yml`) | `azd pipeline config` |
| Tear everything down | `azd down --purge` (or delete `rgSergeTest` in the Azure portal) |

### Notes for large uploads
In Azure, very large single-request uploads (multi-GB) can hit ingress timeouts or request limits. If that becomes a problem, upload to Azure Blob Storage and import from there (Aspire: `builder.AddAzureStorage("storage").RunAsEmulator().AddBlobs("imports")`).
