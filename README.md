# NoSqlSchemaEvolution

ASP.NET Core Minimal API for managing and evolving schemas over MongoDB datasets.

Incoming JSON batches are typed, compared against the current schema, accepted or rejected, and persisted. When accepted, schema changes can be applied and enforced through MongoDB JSON Schema validators.

## Requirements

- .NET 8
- MongoDB (default: `mongodb://localhost:27017`)

## Configuration

MongoDB settings live in `appsettings.json`:

```json
"MongoDb": {
  "ConnectionString": "mongodb://localhost:27017",
  "DatabaseName": "NoSqlSchemaEvolution"
}
```

## Run

```bash
dotnet run
```

In Development, Swagger UI is available for exploring the API. Sample requests are also in `NoSqlSchemaEvolution.http`.

## API

| Method | Path | Description |
|--------|------|-------------|
| `POST` | `/api/datasets/{datasetId}/ingest` | Ingest a batch and create or evolve schema |
| `GET` | `/api/datasets/{datasetId}/schema` | Latest schema |
| `GET` | `/api/datasets/{datasetId}/schema/history` | Previous schema versions |

### Ingestion modes

- **SampleInference** — infer the initial schema from the first batch
- **ManualSchema** — supply fields, types, and required/optional properties up front

### Theta (θ)

Threshold used when a required field is missing from a batch. If its presence ratio falls below θ, the field may be demoted to optional; otherwise the batch is rejected.

## Schema evolution

When a schema already exists:

- Perfect match → update field counts only
- New fields (inferred schemas) → add as optional
- Missing required fields → demote to optional when below θ, else reject
- Type conflicts → resolve when possible, otherwise reject
- Manual schemas → no new fields or type changes

### Type conflict examples

| Existing | Incoming | Result |
|----------|----------|--------|
| Integer | Float | Float |
| String | Integer | String |
| String | Date | Date |
| Boolean | other | Reject |

## Project layout

```
Endpoints/     HTTP routes
Services/      Ingestion, type inference, conflict resolution
Data/          MongoDB repositories and validator sync
Models/        Request/response and schema models
Enums/         Modes, types, field properties
docs/          Persian architecture notes
```

## MongoDB collections

- `schemas` — latest schema per dataset
- `schema_history` — previous versions
- `dataset_{datasetId}` — ingested records (with JSON Schema validator)

## Limitations

- Input must be an array of flat objects
- Nested objects and arrays are not supported
