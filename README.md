# ProtectYou Claims Workbench

A local full-stack workbench for motor and property claims across six insurance markets. Adjusters can search and filter the queue, inspect incidents and policies, submit a claim, update status, record payments, read activity, attach documents, and queue a local repairer message. The database starts with 16 fictional claims. All records and counterparties are synthetic.

## Local setup

### Prerequisites

- .NET 10 SDK
- Node.js 20.19+ or 22.12+ or 24+
- Windows SQL Server LocalDB
- Windows PowerShell 5.1 or later

Restore and verify the two parts independently:

```powershell
dotnet restore claims-workbench.slnx
dotnet build claims-workbench.slnx
npm --prefix client ci
npm --prefix client run build
```

### SQL Server LocalDB

The default [appsettings.json](backend/ProtectYou.Claims.Api/appsettings.json) uses your Local SQL Server / SQL Server DB Connection String. 
```powershell
"ConnectionStrings": {
    "Claims": "<YOUR_CONNECTION_STRING>"
  }
```
Start LocalDB / Deployed DB and run the API:
Below SQL Server Start command for the LocalDB.
```powershell
sqllocaldb start MSSQLLocalDB
dotnet run --project backend/ProtectYou.Claims.Api --urls http://localhost:3000
```

### Running both servers

For Angular hot reload, keep the API running on port 3000 and open a second terminal:

```powershell
npm --prefix client start
```

Use [http://localhost:3000](http://localhost:3000) for the workbench and [http://localhost:3000/swagger](http://localhost:3000/swagger) for the API. The Angular development server is at [http://localhost:4200](http://localhost:4200). At startup, the API applies the included EF Core migration and seeds 16 fictional claims. Set `Database__MigrateAndSeed=false` when schema updates and seed data are managed separately.

## Architecture

| Layer | Responsibility |
|---|---|
| Domain | Models policy and claimant ownership, status transitions, coverage dates, approval limits, settlements, and audit events. |
| Application | Coordinates use cases, validates references and concurrency, projects response models, and defines the persistence contract. |
| Infrastructure | Implements EF Core persistence, SQL Server rowversion, filtered pagination, exposure aggregates, the schema migration, and seed data. |
| API | Composes dependencies, exposes controller-based endpoints and OpenAPI, translates errors to ProblemDetails, and serves the Angular build. |
| Frontend | Uses Angular standalone components, Signals, HttpClient, reactive forms, and Angular Material dialogs. SQL Server remains the source of truth. |

A modular monolith keeps the adjuster workflow and audit trail in one deployment and one database transaction. The application layer depends on Domain and defines the interface implemented by Infrastructure. SQL Server gives the policy and claim records relational constraints, exact decimal amounts, and native concurrency tokens. Angular gives the frontend typed, cancellable reads and local form state without an application-wide store.

Claim submission, status changes, payments, and document attachment are synchronous transactional operations because the adjuster expects immediate confirmation and an updated claim state. A repairer message is an asynchronous workflow in the production direction: the prototype writes it as a local outbox record immediately, while a future durable worker would deliver it in the background with retries and deduplication. EF Core keeps each status/payment/history change in one transaction, stale writes return `409 Conflict` with the latest details reloaded, and the Angular UI exposes loading states, API `400`/`404`/`409` ProblemDetails, and retryable error states without blocking independent reads.

### Architecture Decision Records

**ADR-001: ASP.NET Core for the backend**

- **Decision:** Use ASP.NET Core controllers and a modular application/domain/infrastructure layout.
- **Why:** It provides mature OpenAPI, dependency injection, validation, ProblemDetails, EF Core integration, and good tooling for a .NET solution. It is a straightforward fit for transactional insurance workflows and allows the API to serve the built Angular application in local deployments.

**ADR-002: SQL Server with EF Core**

- **Decision:** Use SQL Server as the system of record and EF Core for migrations and persistence.
- **Why:** Claims require relational policy/claim relationships, exact decimal financial amounts, transactional activity, document metadata, and optimistic concurrency. SQL Server native `rowversion` adds a database-checked concurrency token. LocalDB supports development, while the migration keeps environments reproducible.

**ADR-003: Angular for the frontend**

- **Decision:** Use Angular standalone components with Signals, HttpClient, reactive forms, and Angular Material.
- **Why:** Angular provides typed TypeScript, a coherent component and form model, and strong tooling for a line-of-business workbench. Signals and component state are sufficient for this application; an application-wide state store was not introduced because it would add infrastructure without a demonstrated need.

## Workflow and financial rules

- Submitted claims move to **Under review**. A claim with a repairer can wait for an estimate and then return to review.
- Approval and decline require a decision note. An approval must be positive and within both the claimed amount and the policy limit.
- An approved claim can receive one or more recorded payments. A payment cannot exceed the unpaid approved amount. A declined claim can close directly. An approved claim can close after settlement.
- Exposure is `max(approved − paid, 0)` for approved claims. The dashboard groups amounts by currency and excludes unapproved reserves. It uses the same market scope as the queue.
- Status and payment writes require the latest base64 `rowVersion`. SQL Server checks it again during the write. The change and related activity save together. A conflicting write returns HTTP 409 and the workbench refreshes the details.

## API

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/dashboard/summary?market=SG` | Market counts and outstanding exposure by currency. Omit market for all markets. |
| GET | `/api/claims?search=Tan&status=UnderReview&page=1` | Paginated, most-recently-updated queue. Supports market, status, type, priority, search, page and pageSize. |
| POST | `/api/claims` | Submit a claim against a policy. |
| GET | `/api/markets` and `/api/policies` | Market and existing policy choices. |
| GET | `/api/claims/{id}` | Details, financials, allowed transitions and rowVersion. |
| PATCH | `/api/claims/{id}/status` | Save a transition with status, rowVersion, optional remarks and approval amount. |
| POST | `/api/claims/{id}/payments` | Record a payment with rowVersion, amount and optional reference. |
| GET | `/api/claims/{id}/history` | Read the activity trail. |
| GET, POST | `/api/claims/{id}/documents` | List and attach PDF, JPEG, or PNG files up to 5 MB. Multipart field is `file`. |
| GET | `/api/claims/{id}/documents/{documentId}` | Download a file scoped to the claim. |
| GET, POST | `/api/claims/{id}/messages` | Read and queue local repairer messages. |

```http
PATCH /api/claims/{id}/status
Content-Type: application/json

{"status":"UnderReview","remarks":"Intake verified","rowVersion":"<copy from GET /api/claims/{id}>"}
```

The API uses HTTP 400 for invalid fields or domain values, 404 for missing records, 409 for stale changes or unavailable transitions, and ProblemDetails for error responses.

## Verify

```bash
dotnet test
npm --prefix client test
npm --prefix client run build
```

See the [AI working journal](AI_Working_JOURNAL.md).

## What I'd Tackle Next

- **Authentication and RBAC:** Add an identity provider, authenticated adjuster identity, and role/claim-based authorization.
- **Market-level authorization:** Restrict users to permitted markets and prevent API clients from reading or changing claims outside their scope.
- **Real-time repairer replies:** Replace local message queuing with durable delivery, SignalR/WebSocket notifications, and reply polling or event feeds.
- **Cloud blob storage for documents:** Store uploaded documents in private object storage with malware scanning, signed downloads, retention rules, and SQL metadata only.
- **Production schema lifecycle:** Provision migrations and seed data through deployment tooling instead of startup, for multi-instance deployments.
- **Audit and observability:** Add immutable audit identities, correlation IDs, structured logs, metrics, and alerting for conflict, failure, and latency spikes.
- **Security hardening:** Add content validation, storage quotas, authorization tests, and dependency/API security scanning.

## Scope

This demonstration uses a single demo identity. Repairer messages stay in the local outbox, and payment records represent bookkeeping without a transfer of funds. Small document bytes are stored with metadata in SQL to keep attachment and activity updates atomic. These choices keep the prototype deterministic; authentication, external delivery, private object storage, and production controls are intentionally not represented as complete.
