# Changelog

## [Unreleased]

### Added

- Sign-in with a magic link: `POST /auth/magic-link/request` and `POST /auth/magic-link/consume`, email by SMTP, the signup switch, and the request limits kept in PostgreSQL. `Auth__RateLimitSecret`, `Email__Host`, and `Email__FromAddress` are now required (KZ-E15-T04).
- Accounts and sessions: the `account`, `account_identity`, and `auth_session` tables, `GET /auth/me`, `POST /auth/sign-out`, `POST /auth/sign-out-all`, and the origin check of every request that changes state (KZ-E15-T03).
- Foundation of the C# API: four layers, configuration checked at startup, JSON logs, Problem Details, health endpoints, the OpenAPI contract, and the `auth` schema with its two database roles and the `migrate` command (KZ-E15-T02).

### Changed

- Sem alterações nesta categoria.

### Fixed

- Sem alterações nesta categoria.

### Removed

- Sem alterações nesta categoria.
