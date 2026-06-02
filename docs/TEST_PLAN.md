# Test Plan

This plan documents automated and manual checks for correctness, reliability, and resilience.

## 1) Automated tests (xUnit)
Run all tests:

```bash
dotnet test tests/MeterSystem.Tests/MeterSystem.Tests.csproj
```

### 1.1 Unit tests
- `ReadingRequestValidatorTests`
  - Null request -> invalid
  - Non-positive meter number -> invalid
  - Empty readings -> invalid
  - Invalid timestamp -> invalid
  - Valid request -> mapped to canonical message with UTC timestamps
  - Out-of-order timestamps -> preserved and accepted
- `IngestReadingsServiceTests`
  - Valid request -> publishes and returns accepted result
  - Invalid request -> does not publish, returns invalid result
- `ReadingProcessorTests`
  - Forwards meter number and entries to repository
- `ProtobufRawReadingsParserTests`
  - Decodes the spec's Base64 sample to expected timestamps/values
  - Invalid Base64 -> invalid
  - Non-positive meter number -> invalid

### 1.2 Integration tests (Testcontainers)
- `WorkerPipelineIntegrationTests.Worker_ConsumesQueueMessage_AndPersistsIdempotently`
  - Starts RabbitMQ + PostgreSQL containers
  - Starts real worker host
  - Publishes duplicate messages
  - Verifies exactly two rows stored (idempotency)
- `WorkerPipelineIntegrationTests.Worker_InvalidPayload_IsDeadLetteredAfterRetryLimit`
  - Publishes malformed payload
  - Verifies bounded retries and dead-letter routing to DLQ

## 2) Manual end-to-end verification (Minikube)

### 2.1 Deploy
```bash
./deploy.sh
```

### 2.2 Scenarios
1. **Valid JSON ingestion**
   - `POST /api/readings` with two readings
   - Expected: `202`, rows persisted
2. **Duplicate JSON ingestion**
   - Repeat same payload
   - Expected: `202`, no duplicate DB rows
3. **Out-of-order timestamps**
   - Send timestamps out of order
   - Expected: all entries stored correctly
4. **Invalid JSON payload**
   - Non-positive meter or malformed body
   - Expected: `400` with error message
5. **Raw protobuf ingestion**
   - `POST /api/readings/raw` with Base64 payload
   - Expected: `202`, same values persisted as JSON path
6. **Health endpoint**
   - `GET /health`
   - Expected: `200`

## 3) Future test additions
- API-level integration tests for HTTP model binding edge cases.
- Contract test asserting queue message compatibility between API and worker.
- Optional load test for ingestion bursts and worker throughput.