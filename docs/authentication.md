# Authentication

How a person signs in, and how the API keeps the session. For anyone who protects an endpoint, adds a sign-in method, or reads the session in the web app.

The rules come from the approved [decision record](https://github.com/fradelli/nextjs-kaizen-app/blob/developer/docs/decisions/CSHARP-API-AND-AUTHENTICATION.md). People sign in with Google or a magic link. The password arrives in KZ-E15-T10.

## Operations

| Operation | Needs | Answer |
| --- | --- | --- |
| `POST /auth/magic-link/request` | An email | `202`, the same for every email |
| `POST /auth/magic-link/consume` | The token of a link | `204` with the session cookie |
| `GET /auth/google/start` | A navigation of the browser | Redirect to Google |
| `GET /auth/google/callback` | The answer of Google | Redirect to the web app, with the session cookie on success |
| `POST /auth/google/confirm` | The token of a link | `204` with the session cookie |
| `GET /auth/me` | An open session | `200` with the account ID, the email, and the sign-in methods |
| `POST /auth/sign-out` | Nothing | `204`, also when the session already ended |
| `POST /auth/sign-out-all` | An open session | `204` after every session of the account ends |

The last three have no request limit. Next.js calls `GET /auth/me` for everyone, so a limit by address would block people together.

## Magic link

1. The web app sends the email to `POST /auth/magic-link/request`. The API counts the request, puts it in a queue in memory, and answers. Only then a worker looks for the account, so the answer and its duration tell nothing about it.
2. The worker sends a link to an active account. An email without an account gets one only when signup is on.
3. The link opens `<Auth__AppOrigin>/sign-in/magic-link#token=<token>`. The browser never sends the fragment to a server. The page removes it from the address bar and waits for a click.
4. The click sends the token to `POST /auth/magic-link/consume`, which signs in. It creates the account when none exists and signup is still on.

A link works once, for 15 minutes, and a new one replaces the previous one. The email is in the `locale` of the request, `pt-BR` or `en`, and in English without one. A restart loses at most the requests that wait in the queue, and a failed delivery is not repeated: the person asks for another link.

| Answer of the second operation | Meaning |
| --- | --- |
| `401` with `invalid_link` | Unknown link |
| `403` with `sign_up_closed` | No account exists, and signup is off. The link stays unused |
| `403` with `account_blocked` | The account cannot sign in |
| `409` with `link_already_used` or `link_replaced` | Used, or replaced by a newer one |
| `409` with `sign_in_cancelled` | Every session of the account ended during this sign-in |
| `410` with `link_expired` | Older than 15 minutes |

Every hour, the API deletes the counters of past windows, an owner grant that nobody used, and the links that expired more than a day ago. After that, an old link answers `invalid_link`.

## Google

1. The browser navigates to `/auth/google/start`, with `?locale=pt-BR` or `?locale=en` for a possible email.
2. Google sends it back to `<Auth__AppOrigin>/auth/google/callback`. The API checks `state`, PKCE, and the signature, issuer, audience, expiry, and nonce of the ID token.
3. The browser arrives at `<Auth__AppOrigin>/sign-in/google?result=<result>`.

The Google subject finds the account. The email never attaches Google by itself:

| Google subject | Email | What happens |
| --- | --- | --- |
| Known | Any | Signs in |
| New | Not verified by Google | `email_not_verified` |
| New | No account, in a mailbox that Google runs | Creates the account |
| New | No account, in another mailbox | Sends a link, which creates the account |
| New | Of an account without Google | Sends a link, which attaches Google to it |
| New | Of an account with another Google identity | `external_identity_conflict` |

Google runs the mailbox of `@gmail.com` and of a Workspace account, which has the `hd` claim.

| `result` | Meaning |
| --- | --- |
| `signed_in` | The session is open |
| `check_email` | The person must open the link. With signup off, the answer is the same and no email leaves |
| `google_cancelled` | The person refused at Google |
| `google_failed` | A check failed, or the sign-in took too long. Start again |
| `google_unavailable` | No client is configured, or Google does not answer |
| Another code | The error with that code, such as `sign_up_closed`, `account_blocked`, or `rate_limited` |

The link opens `<Auth__AppOrigin>/sign-in/google#token=<token>`. The page sends the token to `POST /auth/google/confirm` after a click, as the magic link does. The answers are the same, with `external_identity_conflict` (`409`) too. A `sign_in_cancelled` here can also mean that the account appeared or changed after the email left: the person starts again.

A failure of the database during the callback answers `500` with Problem Details, not a page.

### Configure a client

Create one OAuth client for each environment in the Google Cloud Console, of the type web application, with the scopes `openid` and `email`. Its redirect URI is `<Auth__AppOrigin>/auth/google/callback`, and locally `http://localhost:3000/auth/google/callback`.

On your computer, keep the client outside git with user secrets. The API reads them only in development:

```shell
dotnet user-secrets --project src/Kaizen.Api set Auth:Google:ClientId <client ID>
dotnet user-secrets --project src/Kaizen.Api set Auth:Google:ClientSecret <client secret>
```

Elsewhere, set `Auth__Google__ClientId`, `Auth__Google__ClientSecret`, and `Auth__KeysDirectory`. That directory keeps the keys that protect a sign-in between the start and the callback. It must survive a restart, be shared by every instance, and be readable only by the API, because the keys are not encrypted.

## The first owner

The owner signs in for the first time with Google, also when signup is off. An operator runs these commands next to the API, with its configuration:

1. `dotnet Kaizen.Api.dll grant-owner` asks for the email. It lasts one hour, and a new one replaces it. It refuses when the owner already exists, and never prints the email.
2. The owner signs in with Google. In a mailbox that Google does not run, the link comes first. A magic link does not count.
3. `dotnet Kaizen.Api.dll show-owner` prints the account ID, which KZ-E17-T04 links to the workspace.

Both return exit code 1 when there is nothing to do. Do not open the web app with this account before the link to the workspace, or it receives an empty one. In development, use `dotnet run --project src/Kaizen.Api -- grant-owner`.

## Limits

Over a limit, the API answers `429` with `rate_limited` and a `Retry-After` header in seconds.

| Setting, after `Auth__Limits__` | Counts | Default |
| --- | --- | --- |
| `RequestLinkPerAddress` | Requests for any link from one address, also for Google | 5 in 15 minutes |
| `RequestLinkPerEmail` | Requests for any link to one email, with or without an account | 3 in 15 minutes |
| `ConsumeLinkPerAddress` | Uses of any link from one address | 10 in 15 minutes |
| `StartGooglePerAddress` | Starts of a Google sign-in from one address | 20 in 15 minutes |
| `CreateAccountPerAddress` | New accounts from one address, by any method | 3 in 24 hours |
| `CreateAccountInTotal` | New accounts of everyone, by any method | 100 in 24 hours |

Change one with `__Permits` and `__Window`, such as `Auth__Limits__RequestLinkPerEmail__Window=00:15:00`. The window starts at the first use.

The counters live in PostgreSQL, so a restart or a second instance keeps them. They hold an address or an email only as a hash with the key `Auth__RateLimitSecret`. The addresses of one IPv6 `/64` network count together. Behind a proxy, set `Proxy__TrustedNetworks`, or everyone counts as one address.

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
2. In one `IAuthTransaction`, prove the email, get the account from `AccountRegistrar`, and call `SessionOpener.OpenAsync` with that time.
3. Write the token with `SessionCookie.Write`. Never return it in the body or log it.

Store an email only in the form of `EmailNormalizer`.

## Requests that change state

Every method except `GET`, `HEAD`, and `OPTIONS` needs an `Origin` header equal to `Auth__AppOrigin`. Otherwise the API answers 403 with `origin_not_allowed`, before it reads the session. A body must be JSON.

## Logs

The sign-out of every session logs the event `all_sessions_ended` with the number of sessions and the request ID. A link that fails to leave logs `link_not_sent` with the type of the error. A Google sign-in that fails logs `google_sign_in_failed` in the same way, and `google_unavailable` means that Google did not answer. The logs of the OpenID Connect handler are off, because they can carry tokens. No event has an account ID, email, token, or token hash.
