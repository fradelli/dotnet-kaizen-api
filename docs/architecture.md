# Architecture

How the Kaizen API is organized. For anyone who adds a feature. The stack comes from the [decision record](https://github.com/fradelli/nextjs-kaizen-app/blob/developer/docs/decisions/CSHARP-API-AND-AUTHENTICATION.md).

## Projects

The API is a modular monolith. A dependency points only to a project lower in this table.

| Project | Holds | Must not reference |
| --- | --- | --- |
| `Kaizen.Api` | Controllers, request and response types, HTTP errors, OpenAPI, and composition | — |
| `Kaizen.Infrastructure` | Implementations of the ports: database, email, and external services | `Kaizen.Api` |
| `Kaizen.Application` | Use cases, their results, and the ports they need | ASP.NET Core, EF Core, Npgsql, OpenAPI |
| `Kaizen.Domain` | Entities and rules that need no input or output | Any other project, or those packages |

`ArchitectureTests` checks the references.

## Modules

Inside each project, one folder holds one module. `Auth` is the first. A module calls another through a use case, never through its tables or internal types. Code that every module needs stays in the folders that exist now: `Errors`, `Health`, `Http`, `Json`, `OpenApi`, `Persistence`, and `Results`.

A controller calls the use case directly. A read that has no rule can use its port without a use case, as `HealthController` does. The API has no mediator, generic repository, or automatic mapping.

## Errors

- A use case returns `Result<T>`: the value, or an `ApplicationError` for a failure that it expects.
- `ApplicationError` has a kind, which decides the HTTP status, and a public code.
- A controller turns the error into a response with `this.ToProblem(error)`.
- An exception means a defect or an outage. It answers 500 with `internal_error` and never shows its message.

| Kind | Status |
| --- | --- |
| `Invalid` | 400 |
| `Unauthorized` | 401 |
| `Forbidden` | 403 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `Gone` | 410 |
| `RuleViolation` | 422 |
| `RateLimited` | 429, with `Retry-After` |
| `Unavailable` | 503 |

Every error body is Problem Details (`application/problem+json`) with two more fields:

- `code`: stable, in `snake_case`. A client branches on it and never on the texts. `ErrorCodes` has the shared codes.
- `requestId`: the same value as the `X-Request-Id` header.

A request that fails validation has the code `validation_error` and the messages in `errors`, by field.

## HTTP foundation

- **Request ID:** the API keeps the `X-Request-Id` or `X-Correlation-Id` of the caller when it has only letters, digits, `.`, `_`, and `-`, up to 128 characters. Otherwise it creates one.
- **Logs:** one JSON object per line. The request line has method, path, status, and duration. Logs never hold the query, headers, body, IP address, or the message of an unexpected exception, because each can carry personal data. Do not put personal data in a path.
- **Proxy:** the API accepts `X-Forwarded-For`, `X-Forwarded-Host`, and `X-Forwarded-Proto` only from a network in `Proxy__TrustedNetworks`, and only the last hop.
- **Origin:** a request that can change state must come from `Auth__AppOrigin`. See [authentication](authentication.md#requests-that-change-state).
- **CORS:** off. The browser reaches the API and Next.js through one origin.
- **Health:** `/health/live` says that the process runs. `/health/ready` also needs the database, and waits for it for two seconds.

## Contract

`openapi/kaizen-api.json` is generated from the code and committed. CI fails when it is out of date. Next.js will generate its client from it.

Each operation has an explicit name in `camelCase`, verb first, such as `getReadiness`. The generated client uses that name, so renaming it breaks the client.

## Not here yet

- Google and the password arrive with the next tasks of [KZ-E15](https://github.com/fradelli/playbook/blob/main/projects/kaizen/epics/E15-accounts-and-csharp-api/README.md).
- The container image and the deployment arrive with the hosting tasks.
