# Kaizen API

The C# API of Kaizen. It owns accounts, sign-in, and sessions, as the [decision record](https://github.com/fradelli/nextjs-kaizen-app/blob/developer/docs/decisions/CSHARP-API-AND-AUTHENTICATION.md) explains. Schedule, training, and nutrition stay in [`fradelli/nextjs-kaizen-app`](https://github.com/fradelli/nextjs-kaizen-app).

People can sign in with Google or a magic link. The password arrives with a next task.

## Requirements

- .NET SDK 10, at the version of [`global.json`](global.json)
- Docker, for the local PostgreSQL, the test inbox, and the integration tests
- Node.js 24, only for the governance check

## Run

```shell
docker compose up --detach --wait
dotnet run --project src/Kaizen.Api -- migrate
dotnet run --project src/Kaizen.Api
```

The API answers at `http://localhost:5080`. In development, the contract is at `http://localhost:5080/openapi/kaizen-api.json`.

| Local service | Address |
| --- | --- |
| API | `http://localhost:5080` |
| PostgreSQL | `127.0.0.1:5436` |
| Test inbox, SMTP | `127.0.0.1:1027` |
| Test inbox, page | `http://localhost:8027` |

These ports differ from the ones of `nextjs-kaizen-app` and `dotnet-suna-api`, so the three projects can run together. In development, every link arrives in the test inbox.

Do not write `localhost` in a connection string: on Windows it tries IPv6 first and takes about two seconds to connect. Run `migrate` again after a pull that brings a migration.

## Validate

```shell
dotnet restore Kaizen.slnx --locked-mode
dotnet format Kaizen.slnx --no-restore --verify-no-changes
dotnet build Kaizen.slnx --no-restore
dotnet test --solution Kaizen.slnx --no-build
```

After a change to an endpoint, regenerate the contract and commit it. The path is relative to `src/Kaizen.Api`.

```shell
dotnet run --project src/Kaizen.Api --no-launch-profile -- generate-openapi ../../openapi/kaizen-api.json
```

After a change to a package, run `dotnet restore Kaizen.slnx` and commit the `packages.lock.json` files.

## Configuration

The API reads environment variables and stops at startup when one is wrong. The message names the variable and not its value.

| Variable | Required | Meaning |
| --- | --- | --- |
| `Auth__AppOrigin` | Yes | Origin that the browser sees, such as `https://app.example.com`. With `https` outside development |
| `Auth__RateLimitSecret` | Yes | Key that hides addresses and emails in the limit counters. At least 32 random characters |
| `Auth__SignUpEnabled` | No | `true` lets a sign-in method create an account. Off by default |
| `Auth__Limits__*` | No | Size and window of each [limit](docs/authentication.md#limits) |
| `Auth__Google__ClientId`, `Auth__Google__ClientSecret` | No | Both or none. Without them Google sign-in is unavailable. See [how to configure a client](docs/authentication.md#configure-a-client) |
| `Auth__KeysDirectory` | With Google, outside development | Directory that keeps the keys of a running Google sign-in |
| `Database__ConnectionString` | Yes | PostgreSQL connection of the runtime role |
| `Database__MigrationConnectionString` | Only by `migrate` | PostgreSQL connection of the migration role. Do not give it to the running API |
| `Email__Host`, `Email__FromAddress` | Yes | SMTP server and sender of the links |
| `Email__Port` | No | 587 by default. Outside development the connection needs TLS |
| `Email__User`, `Email__Password` | No | Both or none |
| `Proxy__TrustedNetworks__0`, `__1`, … | No | Networks of the proxy, such as `172.20.0.0/16`. Without one the API ignores `X-Forwarded-*` |

`ASPNETCORE_ENVIRONMENT` is `Development`, `Staging` for preview, or `Production`, which is the default.

The passwords and the secret in `compose.yaml` and `appsettings.Development.json` work only in the local containers.

## Documents

- [Architecture](docs/architecture.md): layers, modules, errors, and the HTTP foundation
- [Authentication](docs/authentication.md): Google, the magic link, the first owner, limits, sessions, and how the web app reads them
- [Persistence](docs/persistence.md): database roles, conventions, and migrations
- [Agent rules](CLAUDE.md)
- [Changelog](CHANGELOG.md)
