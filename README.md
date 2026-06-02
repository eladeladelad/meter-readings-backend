# Meter Readings Backend

Backend for receiving meter readings over HTTP, processing them asynchronously via a message queue, and storing them in PostgreSQL — deployed on Minikube.

This README is the **assignment contract**: what interviewers care about (from [Instructions.md](Instructions.md)), what we must deliver, and how we structure code for **loose coupling** so requirements or infrastructure can change without rewriting the core.

---

## What the assignment actually values

[Instructions.md](Instructions.md) §12 ranks submissions on the items below. **Invest time in this order** inside a ~4-hour timebox.

| Priority | Evaluation focus | What “good” looks like |
|----------|------------------|-------------------------|
| 1 | **Correct E2E flow** | `POST /api/readings` → queue → worker → rows in `meter_readings` |
| 2 | **Async + idempotency** | API returns `202` before persist; duplicates do not create extra rows |
| 3 | **SQL + schema** | Dapper/raw SQL; dedup via `PRIMARY KEY (meter_id, value_at)` + `ON CONFLICT` |
| 4 | **Clarity & structure** | Obvious projects, thin API, worker owns persistence, readable commits |
| 5 | **Kubernetes** | `deploy.sh` works; API **outside** cluster; config in manifests not `appsettings.json` |
| 6 | **Git history** | Small commits that tell the story of how the solution was built |
| 7 | **Trade-offs** | Document shortcuts (no DLQ, no persistence volumes, optional raw endpoint skipped) |

§13 reminder: **working E2E beats completeness** — loose coupling should stay **light** (interfaces + DI), not a full enterprise framework.

---

## Mandatory deliverables (§10)

Repository must include:

- [x] **Source code** — API, Worker, Shared
- [x] **Kubernetes manifests** — completed API/Worker deploy YAML; queue + DB as provided
- [x] **SQL setup** — `database/schema.sql` applied (via `deploy.sh`)
- [x] **README** — run instructions + architecture + trade-offs (this file)

---

## Functional requirements (from Instructions)

### Must implement

| § | Requirement | Acceptance |
|---|-------------|------------|
| 2.1–2.2 | `POST /api/readings` | Format validation; `400` / `202`; publish to queue — **implemented** |
| 2.2.3 | Batch, out-of-order | No ordering logic required in worker |
| 3 | Worker | Consume queue; create meter if missing; idempotent inserts |
| 3.1.1 | Deduplication | First `(meter_id, value_at)` kept; later duplicates ignored |
| 4 | PostgreSQL in K8s | Use provided schema/deploy |
| 5 | Message queue in K8s | RabbitMQ recommended (`queue/deploy.yaml`) |
| 6 | Minikube | Complete incomplete API/Worker manifests; external API access |
| 8 | No full ORM | Dapper or raw SQL only |
| 9 | Git | Meaningful commit sequence |

### Optional (only after core E2E)

| § | Requirement |
|---|-------------|
| 2.3 | `POST /api/readings/raw` — Base64 protobuf → same pipeline as JSON — **implemented** |

### Explicit non-goals (§6, §11)

- Production HA, persistent volumes, advanced RabbitMQ tuning
- Authentication, metrics, full retry/circuit-breaker stacks

---

## Loose coupling: design for change

**Goal:** Core behavior (accept readings → process meter batch → store idempotently) must not depend on RabbitMQ, PostgreSQL, or ASP.NET transport details. New requirements or technologies should mean **new adapters**, not rewrites of business flow.

### Layering (ports and adapters — lightweight)

```
                    ┌─────────────────────────────────────┐
  HTTP (ASP.NET)    │  API adapters                       │
  Controllers/      │  ReadingsEndpoint, validators       │
  Minimal APIs      └──────────────┬──────────────────────┘
                                   │ depends on
                    ┌──────────────▼──────────────────────┐
                    │  Application (use cases)            │
                    │  IngestReadingsHandler              │
                    │  ProcessMeterReadingsHandler        │
                    └──────────────┬──────────────────────┘
                                   │ depends on ports (interfaces)
          ┌────────────────────────┼────────────────────────┐
          │                        │                        │
┌─────────▼─────────┐   ┌──────────▼──────────┐   (future parsers)
│ IReadingPublisher │   │ IMeterReadings       │
│  (port)           │   │  Repository (port)   │
└─────────┬─────────┘   └──────────┬──────────┘
          │                        │
┌─────────▼─────────┐   ┌──────────▼──────────┐
│ RabbitMqPublisher │   │ PostgresMeter       │
│ (adapter)         │   │ ReadingsRepository  │
└───────────────────┘   │ (Dapper adapter)    │
                        └─────────────────────┘
```

- **Domain / contracts** (`MeterSystem.Shared`): `MeterReadingMessage` — no RabbitMQ or Npgsql references.
- **Application**: orchestration only; depends on **ports** (interfaces).
- **Infrastructure**: RabbitMQ, PostgreSQL, protobuf parser — **adapters** implementing ports.
- **Host** (`Program.cs`): composition root — wire concrete adapters to interfaces.

### Ports (interfaces) to introduce

| Port | Owner | Responsibility | Swap example |
|------|--------|----------------|--------------|
| `IReadingPublisher` | API | Send accepted batch to messaging | RabbitMQ → Azure Service Bus |
| `IReadingConsumer` / hosted consumer | Worker | Receive messages | Different client library or broker |
| `IMeterReadingsRepository` | Worker | Ensure meter + insert readings | PostgreSQL → SQL Server |
| `IReadingMessageFactory<ReadingsRequest>` | API | Parse/validate JSON request into canonical message | Stricter rules or alternative validators |
| `IReadingMessageFactory<RawReadingsRequest>` | API (optional) | Parse/validate Base64 protobuf into canonical message | Add new binary format without changing ingest flow |
| `IReadingProcessor` | Worker | One method: process `MeterReadingMessage` | Used by consumer and tests |

Keep interfaces **small** (Interface Segregation). One fat `IMeterService` couples everything.

### What stays stable when requirements change

| Change | Touch |
|--------|--------|
| New validation rules | Update `IReadingMessageFactory<ReadingsRequest>` + unit tests |
| New endpoint (e.g. raw protobuf) | New `IReadingMessageFactory<TRequest>` → same generic ingest + publisher |
| Replace RabbitMQ | New adapter for `IReadingPublisher` / consumer; handlers unchanged |
| Replace PostgreSQL | New `IMeterReadingsRepository`; SQL inside adapter only |
| New field on reading | Shared DTO + repository SQL + validator |
| Sync API instead of queue | New “publisher” that calls `IReadingProcessor` directly (not needed now) |

### SOLID (how we apply it here)

| Principle | Practice |
|-----------|----------|
| **S** | API: HTTP + validate + publish. Worker: consume + `IReadingProcessor`. Repository: SQL only. |
| **O** | Add behavior via new classes implementing ports, not `if (broker == "rabbit")` in handlers. |
| **L** | Test doubles and real adapters both satisfy port contracts. |
| **I** | Separate publish, consume, repository, validate, parse — do not merge into one interface. |
| **D** | Handlers and endpoints depend on abstractions; infrastructure registered in DI. |

### Patterns — use when they reduce coupling

| Pattern | Use |
|---------|-----|
| **Dependency injection** | All ports wired in `Program.cs` / extension methods |
| **Repository** | Hide SQL/Dapper behind `IMeterReadingsRepository` |
| **Strategy** | `IReadingMessageFactory<TRequest>` for JSON/protobuf request mapping |
| **Adapter** | RabbitMQ and Postgres classes implement ports |
| **Shared contract** | Single queue message DTO in `MeterSystem.Shared` |

Avoid for this task: MediatR pipelines, generic “Unit of Work”, event sourcing — they add coupling to frameworks, not to ports.

### Configuration and technology boundaries

- **Connection strings, hostnames, queue names** → Kubernetes env vars (§6.1), read via `IOptions<T>` or `IConfiguration` in adapters only.
- **Do not** reference `RabbitMQ.Client` or `Npgsql` in API endpoints or `IReadingProcessor`.
- **Do** keep JSON property names on DTOs (`meter_number`, `readings`) in Shared so API and worker share one contract.

---

## Suggested project layout

```
src/
  MeterSystem.Shared/
    Contracts/         # IReadingPublisher, IMeterReadingsRepository (ports used by both hosts if needed)
    Models/              # MeterReadingMessage, request/response DTOs
  MeterSystem.Api/
    Endpoints/
    Validation/          # ReadingRequestValidator
    Infrastructure/      # RabbitMqReadingPublisher : IReadingPublisher
    Application/         # IngestReadingsHandler
  MeterSystem.Worker/
    Application/         # ReadingProcessor : IReadingProcessor
    Infrastructure/
      Messaging/         # RabbitMqConsumer
      Persistence/       # PostgresMeterReadingsRepository
```

---

## Implementation order (E2E first)

1. **Shared** — message DTO + port interfaces  
2. **Worker** — `PostgresMeterReadingsRepository` + `ReadingProcessor` (test with fake message)  
3. **Worker** — RabbitMQ consumer adapter  
4. **API** — validator + `IngestReadingsHandler` + `RabbitMqReadingPublisher`  
5. **K8s** — env, API `Service` (NodePort), verify `deploy.sh`  
6. **Docs** — fill decision table + manual `curl` tests  
7. **Optional** — protobuf parser implementing `IReadingPayloadParser`  

---

## Architecture decisions

| Topic | Decision | Rationale |
|-------|----------|-----------|
| Messaging | RabbitMQ, queue `meter.readings`, default exchange | Provided; async §7; minimal topology |
| Message body | JSON `MeterReadingMessage` (camelCase) | Shared contract between API and worker |
| Idempotency | DB `ON CONFLICT DO NOTHING` | §3.1.1; correct under concurrency |
| Coupling style | Ports + adapters (lite) | Swap broker/DB without changing handlers |
| ORM | Dapper + Npgsql | §8 requirement |
| API exposure | NodePort `30080` → container `8080` | §2.1 external access via `minikube service` |
| Ack model | Manual ack after DB commit; nack + requeue on failure | At-least-once + idempotent DB |

---

## Run instructions

**Prerequisites:** .NET SDK (`global.json`), Docker, Minikube, `kubectl`, Bash (or adapt `deploy.sh`).

```bash
./deploy.sh
minikube service metersystem-api --url   # after API Service is added
```

**Example:**

```bash
curl -X POST "<API_URL>/api/readings" \
  -H "Content-Type: application/json" \
  -d '{"meter_number":12345,"readings":{"2026-03-18T10:15:00Z":1234.56,"2026-03-18T10:00:00Z":1234.51}}'
```

**Verify DB:**

```bash
kubectl exec -it "$(kubectl get pod -l app=postgres -o jsonpath='{.items[0].metadata.name}')" -- \
  psql -U postgres -d meters -c "SELECT * FROM meter_readings ORDER BY value_at;"
```

---

## Automated tests

Unit + integration tests live in `tests/MeterSystem.Tests` (xUnit):

```bash
dotnet test tests/MeterSystem.Tests/MeterSystem.Tests.csproj
```

Coverage: request validation, generic ingest pipeline behavior, processor→repository forwarding, protobuf decoding of the spec Base64 sample, and end-to-end worker persistence/idempotency via Testcontainers (RabbitMQ + PostgreSQL).

## Manual verification (idempotency & async)

- [x] Valid payload → `202`; data appears after short delay  
- [x] Same payload twice → no duplicate rows for same timestamp  
- [x] Timestamps reversed in `readings` → all rows stored  
- [x] Malformed JSON / bad types → `400`  
- [x] New `meter_number` → row in `meters` + readings  
- [x] `POST /api/readings/raw` with Base64 protobuf → same stored result as JSON  

All scenarios above were verified end-to-end on Minikube (Docker driver): API → RabbitMQ → Worker → PostgreSQL.

---

## Git commit strategy (§9)

Example sequence:

1. `docs: README aligned with assignment and coupling guidelines`  
2. `feat(shared): contracts and message DTO`  
3. `feat(worker): repository and reading processor`  
4. `feat(worker): rabbitmq consumer adapter`  
5. `feat(api): readings endpoint and publisher adapter`  
6. `feat(k8s): complete manifests and external service`  

---

## Known gaps and next steps

- **End-to-end verified on Minikube** (Docker driver, .NET 8 images): valid/duplicate/invalid/out-of-order JSON and the Base64 protobuf path all behave as specified. On Windows the deploy steps were run directly in PowerShell (image names pinned via `ContainerRepository`); `deploy.sh` runs the same sequence on Linux/macOS.
- Poison-message handling is implemented: retry with `x-retry-count`, then dead-letter to `meter.readings.dlq`.
- Health/readiness probes exist on the **API**; the worker has no HTTP health (no web server). Next: lightweight worker liveness signal.
- Automated integration test exists (`WorkerPipelineIntegrationTests`) and validates RabbitMQ → worker → PostgreSQL idempotency using Testcontainers.
- RabbitMQ/Postgres K8s volumes are ephemeral (acceptable per brief).
- Projects target **.NET 8 (LTS)** rather than the scaffolded .NET 10, so they build/deploy on the installed SDK.

---

## References

- [Instructions.md](Instructions.md) — authoritative task spec  
- [database/schema.sql](database/schema.sql)  
- [deploy.sh](deploy.sh)
- [docs/ARCHITECTURE_DECISIONS.md](docs/ARCHITECTURE_DECISIONS.md) — key technical choices and trade-offs
- [docs/TEST_PLAN.md](docs/TEST_PLAN.md) — automated + manual verification scenarios
