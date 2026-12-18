# Invokable.WebService

Ein Webservice-Layer für die Invokable job-execution library: REST-API und Dashboard als Module im Generic Host der Host-Anwendung.

## Modules

Die WebService-Funktionen sind als Module organisiert und werden über `AddWebService` registriert:

```csharp
services.AddInvokable(builder =>
{
    builder.AddWebService(port, webService =>
    {
        webService.AddRestAPI();
        webService.AddDashboard();
    });
});
```

## Authentication

Standardmäßig sind die Endpoints offen. Sobald ein Modul seine Authentifizierung konfiguriert, Require'n seine Endpoints einen authentifizierten Request.

**REST API** — API-Key und/oder Bearer-Token:

```csharp
webService.AddRestAPI(api =>
{
    api.UseApiKey(options => options.Keys.Add("my-key"));       // Header: X-API-Key
    api.UseJwt(options => options.TokenValidator = myValidator); // Header: Authorization: Bearer
});
```

`TokenValidator` ist ein Vertrag (`IWebServiceTokenValidator`), den die Host-Anwendung mit ihrer Token-Infrastruktur implementiert (z. B. eine JWT-Library).

**Dashboard** — Basic Authentication:

```csharp
webService.AddDashboard(dashboard =>
{
    dashboard.UseBasicAuthentication(options =>
    {
        options.Realm = "Invokable";
        options.Validator = new MyUserValidator();   // IDashboardCredentialValidator
    });
});
```

`MyUserValidator` implementiert `IDashboardCredentialValidator` und prüft gegen den User-Store der Anwendung. Der Browser zeigt den nativen Login-Dialog.

**Hinweise:** Die Ausnahme-Endpoints (`/health`) bleiben offen. Basic Authentication überträgt die Credentials Base64-kodiert — TLS voraussetzen. Der API-Key und die Dashboard-Credentials sind voneinander getrennt: Ein API-Key gewährt keinen Dashboard-Zugriff.

Invokable.WebService adds a web service layer to [Invokable.Core](https://github.com/Invokable-Framework/Invokable.Core) — a small, extensible job-execution library for .NET. It hosts a Kestrel web server inside the generic host of the host application, so the REST API and the dashboard share the dependency-injection container, the job registry, and the lifecycle of the application.

The web service is not a separate process. A single call in the existing `AddInvokable` configuration starts the server together with the application; stopping the host stops the server gracefully.

## Packages

| Package | Purpose |
|---|---|
| `Invokable.WebService.Abstractions` | The web service itself: Kestrel hosting inside the application's generic host and a health endpoint. |
| `Invokable.WebService.RestAPI` | The classic REST API: jobs, job tasks, journals, executions, and the pipeline and execution condition diagnostics — data transferred 1:1 from Invokable.Core. |
| `Invokable.WebService.Dashboard` | The dashboard: a built-in web page that shows the health and the current state of all jobs, with its own data endpoints. The dashboard works without the REST API package and without MVC. |

## Installation

```bash
dotnet add package Invokable.WebService.Abstractions
dotnet add package Invokable.WebService.RestAPI      # optional
dotnet add package Invokable.WebService.Dashboard    # optional
```

The packages target .NET 8.0, 9.0, 10.0, and 11.0.

## Quick start

```csharp
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddInvokable(configure =>
{
    configure.ConfigureJobs(jobs =>
    {
        jobs.Add<MyWorker>(worker => worker.RunAsync, job => job.Id("my-worker"));
    });

    configure.AddWebService(8080, webService =>
    {
        webService.AddRestAPI();
        webService.AddDashboard();
    });
});

await builder.Build().RunAsync();
```

The application now serves:

| Endpoint | Added by | Description |
|---|---|---|
| `GET /health` | Abstractions | Health status, for load balancers and Kubernetes probes. |
| `GET /api/jobs` | RestAPI | All registered jobs. |
| `GET /api/jobs/{jobId}` | RestAPI | One registered job. |
| `GET /api/jobs/{jobId}/tasks?limit=10` | RestAPI | The recorded job tasks of a job, newest first. |
| `POST /api/jobs/{jobId}/execute` | RestAPI | Executes a job. Synchronous by default; `?wait=false` returns immediately with the job task identifier. |
| `POST /api/jobs/{jobId}/enable` | RestAPI | Enables a job; executions are admitted again. |
| `POST /api/jobs/{jobId}/disable` | RestAPI | Disables a job; every execution is skipped until it is enabled again. |
| `PATCH /api/jobs/{jobId}` | RestAPI | Updates a job; the body carries `name` and/or `enabled`, `null` fields keep their current value. |
| `GET /api/tasks/{jobTaskId}` | RestAPI | The status, result, and journal of one execution. |
| `POST /api/tasks/{jobTaskId}/cancel` | RestAPI | Cancels a pending or running execution and waits for completion. |
| `GET /api/tasks/{jobTaskId}/journal` | RestAPI | The journal entries of one execution. |
| `GET /api/pipeline/middleware` | RestAPI | The registered execution middleware types in pipeline order. |
| `GET /api/execution-conditions/groups` | RestAPI | The registered condition groups with their condition types. |
| `GET /` | Dashboard | The dashboard page. The UI path is configurable (`dashboard.Path`, default `/`). |
| `GET /app.js`, `GET /style.css` | Dashboard | The assets of the dashboard, served below the UI path. |
| `GET /api/dashboard/jobs` | Dashboard | The jobs of the dashboard, including running and queued counts. The dashboard data endpoints always live below the fixed prefix `/api/dashboard`, independent of the UI path. |
| `GET /api/dashboard/jobs/{jobId}/tasks?limit=10` | Dashboard | The recorded job tasks of a job, newest first. |
| `POST /api/dashboard/jobs/{jobId}/execute` | Dashboard | Executes a job; returns immediately with the job task. |
| `POST /api/dashboard/tasks/{jobTaskId}/cancel` | Dashboard | Cancels a pending or running execution. |
| `POST /api/dashboard/jobs/{jobId}/update` | Dashboard | Updates a job; the body carries `name` and/or `enabled`. Used by the options dialog of the UI. |
| `GET /api/dashboard/events` | Dashboard | Server-sent events: `job` signals for every lifecycle change and `journal` events that carry each recorded entry, so the dashboard updates live. |

### Executing a job through the REST API

The REST API transfers the data of Invokable.Core 1:1 — jobs, job tasks, journal entries, pipeline middleware, and condition groups are exposed as they are registered, without derived or aggregated fields.

```bash
curl -X POST http://localhost:8080/api/jobs/my-worker/execute \
     -H "Content-Type: application/json" \
     -d '{"arguments": {"message": "hello"}}'

# Fire-and-forget with polling:
curl -X POST "http://localhost:8080/api/jobs/my-worker/execute?wait=false"
curl http://localhost:8080/api/tasks/<jobTaskId>
```

## Configuration

`AddWebService(int port, Action<InvokableWebServiceConfigurationBuilder>? configure)` accepts a callback for the web service options:

```csharp
configure.AddWebService(8080, webService =>
{
    webService.BindAddress = IPAddress.Loopback;   // default: all interfaces
    webService.HealthEndpointPath = "/alive";      // default: "/health"
});
```

The dashboard accepts its own options:

```csharp
webService.AddDashboard(dashboard =>
{
    dashboard.Path = "/status";                    // default: "/" (the root of the web service)
    dashboard.Title = "My Jobs";
});
```

The dashboard updates live: it subscribes to `GET /api/dashboard/events` (server-sent events) instead of polling. Every lifecycle change of a job task arrives as a `job` event, and every journal entry of the selected task arrives as a `journal` event with its full content — the journal of a running task streams like `tail -f`. The status bar shows the connection state and the browser reconnects automatically.

The dashboard is operational: every job carries a run button that opens a dialog for optional JSON arguments (`POST /api/dashboard/jobs/{jobId}/execute`, `202 Accepted`) — the dialog lists the arguments the target method expects — and running or queued executions can be cancelled from the task table (`POST /api/dashboard/tasks/{jobTaskId}/cancel`). The task list offers status filter chips (All, Running, Pending, Completed, Failed), sortable columns, and a duration sparkline of the recent executions. The journal opens inline below the selected task with an "errors only" filter, and journal entries that carry an exception offer an expandable stack trace. The ⓘ button in the jobs header opens an information dialog with the registered middleware and condition groups. The selection is reflected in the URL, so a view survives a reload and can be shared; the panes can be resized with the splitter.

Features add themselves exactly once: `AddRestAPI()`, `AddDashboard()`, and custom feature packages can be combined in any order without duplicate registrations. Custom endpoints can be mapped directly on the same builder:

```csharp
webService.MapEndpoints(endpoints => endpoints.MapGet("/ping", () => Results.Ok("pong")));
```

## How it works

`AddWebService` registers Kestrel as the `IServer` of the application and adds one hosted service that composes the request pipeline when the generic host starts. The pipeline resolves every service from the host application's container — there is no nested service provider, no duplicate singletons, and no separate configuration. Endpoints and controllers inject `IJobService`, `IJobTaskService`, or any other service of the application directly.

The REST API uses ASP.NET Core MVC (`AddControllers`). The health endpoint, the dashboard, and its data endpoints are lightweight endpoints without an MVC dependency — the dashboard therefore works with only the Abstractions and Dashboard packages.

## Development

While `Invokable.Abstractions` is not published to nuget.org, the packages are packed into the local feed of this repository:

```bash
dotnet pack ../Invokable.Core/src/Invokable.Abstractions/Invokable.Abstractions.csproj -o local-feed
dotnet pack src/Invokable.WebService.Abstractions/Invokable.WebService.Abstractions.csproj -o local-feed
dotnet pack src/Invokable.WebService.RestAPI/Invokable.WebService.RestAPI.csproj -o local-feed
dotnet pack src/Invokable.WebService.Dashboard/Invokable.WebService.Dashboard.csproj -o local-feed
```

Inside the umbrella repository, the `UseLocalInvokable` switch builds against the local `Invokable.Core` projects instead of the packages.
