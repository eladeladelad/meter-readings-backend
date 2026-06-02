# Architecture Decisions

This document captures the core technical decisions for the meter readings backend.

## Decision 1: Async ingestion via RabbitMQ
- **Context:** API should accept readings quickly and process persistence asynchronously.
- **Decision:** `POST /api/readings` and `POST /api/readings/raw` validate/parse requests and publish `MeterReadingMessage` to RabbitMQ; worker persists to PostgreSQL.
- **Rationale:** Decouples HTTP latency from DB operations and supports bursty ingestion.
- **Trade-off:** At-least-once delivery means duplicates are possible and must be handled downstream.
- **Status:** Implemented.

## Decision 2: Idempotency enforced in the database
- **Context:** Queue redelivery and client retries can create duplicate events.
- **Decision:** Keep schema constraint `PRIMARY KEY (meter_id, value_at)` and use `ON CONFLICT DO NOTHING` when inserting readings.
- **Rationale:** Correct under concurrency and simpler than app-level de-dup checks.
- **Trade-off:** First write wins for a `(meter_id, value_at)` pair.
- **Status:** Implemented and validated by unit/integration tests.

## Decision 3: Lightweight ports-and-adapters architecture
- **Context:** Keep code easy to evolve while remaining timebox-friendly.
- **Decision:** Separate API transport, application services, and infrastructure adapters (`RabbitMqReadingPublisher`, `PostgresMeterReadingsRepository`, `RabbitMqConsumerService`).
- **Rationale:** Improves separation of concerns and supports infrastructure swaps with minimal changes.
- **Trade-off:** Slightly more abstractions than a single-layer app.
- **Status:** Implemented.

## Decision 4: Generic strategy for input formats
- **Context:** JSON and protobuf ingestion paths shared almost identical orchestration.
- **Decision:** Use `IReadingMessageFactory<TRequest>` + generic `IngestService<TRequest>` for mapping/validation to canonical `MeterReadingMessage`.
- **Rationale:** Open/Closed: new input formats can be added by introducing one strategy implementation.
- **Trade-off:** Generic DI registrations are a bit less obvious for newcomers.
- **Status:** Implemented.

## Decision 5: Poison-message handling with bounded retries + DLQ
- **Context:** Invalid/poison payloads should not requeue forever.
- **Decision:** Worker tracks `x-retry-count`; retries up to `MaxRetryCount`; then publishes to dead-letter queue (`meter.readings.dlq`).
- **Rationale:** Fail-fast behavior and operational safety under malformed messages.
- **Trade-off:** Requires DLQ monitoring/operational procedure.
- **Status:** Implemented and integration-tested.

## Decision 6: .NET 8 LTS target
- **Context:** Environment has .NET 8 SDK installed and requires stable builds.
- **Decision:** Target `net8.0` and align package versions accordingly.
- **Rationale:** Reliable local build/deploy and long-term support runtime.
- **Trade-off:** New preview APIs from newer SDKs are not used.
- **Status:** Implemented.

## Decision 7: Container naming pinned via project files
- **Context:** `dotnet publish -t:PublishContainer` default naming can diverge from deployment manifests.
- **Decision:** Set `ContainerRepository` in API/Worker csproj to `metersystem-api` / `metersystem-worker`.
- **Rationale:** Makes `deploy.sh` and Kubernetes manifests deterministic.
- **Trade-off:** Slight coupling between project metadata and manifest image names.
- **Status:** Implemented.