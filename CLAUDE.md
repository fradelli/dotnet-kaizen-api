# Kaizen API rules

Rules for working in `fradelli/dotnet-kaizen-api`, the C# API of Kaizen. Shared rules live in the playbook; this file holds what is specific to this repository.

## Playbook

The roadmap and the shared standards live in [`fradelli/playbook`](https://github.com/fradelli/playbook), cloned locally at `../../pb/playbook`. Tasks of this repository use the `KZ-` prefix.

- Before implementing, read the playbook [`CLAUDE.md`](https://github.com/fradelli/playbook/blob/main/CLAUDE.md), then [`projects/kaizen/ACTIVE.md`](https://github.com/fradelli/playbook/blob/main/projects/kaizen/ACTIVE.md), then only the selected task and its Inputs.
- Follow the standards the task cites, and always the [writing](https://github.com/fradelli/playbook/blob/main/standards/general/writing.md) and [pull request](https://github.com/fradelli/playbook/blob/main/standards/general/pull-requests.md) standards.
- Change roadmap tasks, status, and `ACTIVE.md` only in the playbook, following its [integration standard](https://github.com/fradelli/playbook/blob/main/standards/general/playbook-integration.md).
- Put a new rule where the integration standard's placement table says.

## Code

- Read [`docs/architecture.md`](docs/architecture.md) before adding a module, an error, or an endpoint, and [`docs/persistence.md`](docs/persistence.md) before changing a table, and [`docs/authentication.md`](docs/authentication.md) before touching a session.
- Follow the approved [decision record](https://github.com/fradelli/nextjs-kaizen-app/blob/developer/docs/decisions/CSHARP-API-AND-AUTHENTICATION.md). Change it before the code when they differ.
- Touch only the `auth` schema. Prisma owns `public`.
- Keep package versions in `Directory.Packages.props`, on the 10.x line for Microsoft and Npgsql packages.
- Never edit `openapi/kaizen-api.json` by hand; regenerate it with the command in [`README.md`](README.md#validate).
- Never apply a migration at startup.

## Git and validation

- Start from `develop`. Name the branch `claude/<task ID>-<description>` or `codex/<task ID>-<description>`.
- Run the commands of [`README.md`](README.md#validate) before a commit.
- Add the entry to `CHANGELOG.md` in the task pull request.
- Never commit credentials, tokens, personal data, or local environment files. This repository is public.

## Agent adapters

The [`fradelli`](.claude/agents/fradelli.md) agent and its [Codex version](.codex/agents/fradelli.toml) only point to the playbook workflow. [`docs/agents/repository-map.json`](docs/agents/repository-map.json) gives it the checks, rules, and generated files of this repository. Update the map when a check or a path changes, and validate it with `npm run skill:check -- <this checkout>` in the playbook.
