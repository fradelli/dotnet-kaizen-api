# Authentication

How the API keeps the session of an account. For anyone who protects an endpoint, adds a sign-in method, or reads the session in the web app.

The rules come from the approved [decision record](https://github.com/fradelli/nextjs-kaizen-app/blob/developer/docs/decisions/CSHARP-API-AND-AUTHENTICATION.md). No sign-in method exists yet: Google and the magic link arrive in KZ-E15-T04, and the password in KZ-E15-T10.

## Operations

| Operation | Needs | Answer |
| --- | --- | --- |
| `GET /auth/me` | An open session | `200` with the account ID, the email, and the sign-in methods |
| `POST /auth/sign-out` | Nothing | `204`, also when the session already ended |
| `POST /auth/sign-out-all` | An open session | `204` after every session of the account ends |

None of them has a request limit. Next.js calls `GET /auth/me` for everyone, so a limit by address would block people together.

## Read the session in the web app

Send only the session cookie to `GET /auth/me`.

| Answer | Meaning |
| --- | --- |
| `200` | The session is open. Use `id` to find the workspace |
| `401` with `invalid_session` | No session, or an expired, revoked, or blocked one. The cause is not told |
| Anything else, or no answer | The API is unavailable. Keep the cookie and open no protected data |

Do not keep the result between requests. A session that ends is refused at the next check.

## Protect an endpoint

Add `[Authorize]` to the action and read `HttpContext.GetCurrentSession()`. Without `[Authorize]`, the API does not read the session.

## Session

| Item | Value |
| --- | --- |
| Token | 32 random bytes, in base64url. The database keeps only the SHA-256 hash |
| Cookie | `__Host-kaizen_session`, `HttpOnly`, `Secure`, `SameSite=Lax`, path `/`, 90 days. In development, `kaizen_session` without `Secure` |
| Idle limit | 30 days. A check moves it, at most once in 24 hours |
| Total limit | 90 days after the sign-in |

The idle limit counts from the last extension, not from the last request. A session can therefore end up to 24 hours before 30 days without use.

## Changes at the same time

An operation that changes a session locks the account first and the session second, then reads both again.

- **Check and revocation:** the revocation wins. A check that waited for it answers 401 and extends nothing.
- **Two checks:** both succeed, and only one moves the idle limit.
- **Sign-in and sign-out of every session:** `account.sessions_revoked_at` keeps the time of the last one. A sign-in that started before it opens no session.

## Add a sign-in method

1. Take the time before checking the proof.
2. In one `IAuthTransaction`, identify or create the account, save it, and call `SessionOpener.OpenAsync` with that time.
3. Write the token with `SessionCookie.Write`. Never return it in the body or log it.

Store an email only in the form of `EmailNormalizer`.

## Requests that change state

Every method except `GET`, `HEAD`, and `OPTIONS` needs an `Origin` header equal to `Auth__AppOrigin`. Otherwise the API answers 403 with `origin_not_allowed`, before it reads the session. A body must be JSON.

## Logs

The sign-out of every session logs the event `all_sessions_ended` with the number of sessions and the request ID. It has no account ID, email, token, or token hash.
