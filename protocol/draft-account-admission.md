# Draft: account authentication and v2 world admission

Status: Draft for #45/#25 review only. Not a wire standard or implementation. [v1](README.md) remains unchanged. ADR [0008](../docs/decisions/0008-account-authentication.md) is Proposed. #25 assigns numeric opcodes, final version negotiation, transport frame limits and snapshot/delta encoding; do not reserve invented wire values here.

## HTTPS account boundary

Proposed paths are versioned under /api/v1. Request/response JSON schemas, status mapping and limits must be finalized before #47 integration. All credentials over HTTPS, Cache-Control no-store; no redirect with credentials; generic public error body, no lookup enumeration. Same-origin browser cookie plus CSRF, native Authorization bearer; do not accept both credentials on one request. Account session and game ticket separate.

| Operation | Logical inputs / outputs | Authorization |
| --- | --- | --- |
| POST /accounts | email, password -> generic accepted | Public, bounded and asynchronous email delivery |
| POST /accounts/verify-email | one-use proof -> verification result | Purpose-bound proof; no session creation |
| POST /sessions | email, password -> short-lived MFA challenge or restricted enrollment state | Public bounded credentials |
| POST /sessions/mfa | challenge, OTP -> new authenticated account session | Bound challenge, one-use, verified factor |
| POST /authenticators/enroll, /confirm | enrollment challenge, confirmation code -> recovery codes once | Restricted enrollment after password+verified email or fresh full auth |
| POST /sessions/recovery-code | challenge, code -> restricted recovery session | Password + one-use recovery code; no game ticket |
| POST /password-reset/request, /confirm | email; proof and new password -> generic accepted/result | Public, expiring one-use proof, revoke sessions on success |
| POST /accounts/email-change/request, /confirm | new email; confirmation proof(s) -> result | Fresh full auth for request; bound proof(s); atomic change and revoke |
| GET /sessions; DELETE /sessions/{sessionId} | authorized session metadata, revocation | Account owner; sensitive operations require fresh auth as specified |
| GET /characters; POST /characters | owned roster; display name/group/appearance -> character ID | Full account session, cap/name/group constraints |
| POST /game-admissions | character ID, target world ID, supported gameplay version, join/reattach purpose -> 32-byte ticket, expiresAt, resolved endpoint | Current fully authenticated session, ownership, world/lease eligibility |
| POST /sessions/logout | revoke current account session -> result | Current session |

Browser server sets session cookie on successful full auth; native receives opaque base64url credential only in HTTPS body. Challenge and action proofs separate from session. Account may verify/recover before full MFA enrollment but cannot issue tickets. Never return account ID as authorization credential. Rate limit per purpose; proposed challenge 5 minutes, verification 24 hours, password reset/email change 15 minutes, game ticket 30 seconds, password attempt budgets in ADR, MFA 5 per challenge and 10 per account/15 minutes plus IP/global cap, email send 3 per account/hour and 20 per IP/hour, bounded provider retry; tune after abuse/load evidence. Bounded JSON input e.g. 8 KiB for credential operations, no unbounded arrays/strings; roster pagination max 50 per request, no auth secrets in error bodies. Exact configurable limits remain engineering review/benchmark.

## Gameplay sequence

1. Establish TLS TCP or WSS (#25/#76). Reject invalid frame or version within finite preauth budget. Existing v1 ClientHello is not proof and never permits gameplay. #25 selects explicit legacy handshake-only endpoint behavior or version rejection.
2. ClientHello(version, platform) -> negotiation response; not admission. No gameplay input before authorized snapshot.
3. JoinWorld or ReattachWorld carries fixed 32-byte opaque ticket only (plus opcode; 33 bytes before transport framing if #25 retains one-byte opcode). Ticket record determines identity and target; no client-chosen owner fields, no email/password. Reattach purpose and generation bound server-side, not guessed from client.
4. Authoritative ticket consumption and lease reservation commit together outside tick. Verify auth version, session deadline, account/character ownership, world/group/config version, purpose, lease state and capacity. Gate state changes serialized with admission. Reject or safely cancel reservation if world unavailable. A connection cannot switch principal after admission.
5. Load verified save outside tick, enqueue admission for common cutoff; on reattach preserve retained entity and discard stale generation input. Publish PlayerSpawned or Reattached with generation-bound state, server tick, entity identity and authoritative initial snapshot; #25 defines encoding and ordering. No network or DB await on tick. If admission cannot complete in bounded time, close and reconcile operation. No retry of consumed ticket.
6. Ordered intents/deltas only on current connection and generation, bounded messages/queues. Revoke/disconnect fences old admission; lifecycle event and save at approved cutoff; reattach with newly issued ticket and fresh snapshot.

## Rejection categories

UnsupportedVersion, Malformed, AdmissionDenied (invalid/expired/replayed/wrong-scope credential or unauthorized account/character), CharacterUnavailable (only after authenticated ownership established; active/retained incompatible lease), WorldUnavailable (maintenance/capacity or group policy where authorized), ServiceUnavailable (store/fencing/timeout). No account existence leak, raw exception, token or precise validation detail. Map to adapter-specific close/error semantics in #25; no invented numeric values. Repeated malformed/overload closes; reject stale generation even if transport still connected. On ambiguous operation state preserve lease and fail closed, do not create new player.

## State and verification

Account: pending verification -> restricted enrollment -> full authenticated session -> revoked/expired. Character: inactive -> reserved -> active -> retained (unexpected transport loss only if #25 approves) -> active with new generation or saving -> inactive. Cancel reservation through durable reconciliation; save failure/unconfirmed owner -> recovery-required, no new owner. Archive/delete only inactive after lease/save checks. Security revocation never allows reattach. Ordinary logout differs from disconnect. Define all remaining timers in #25/#48 from retail evidence and operational measurement, not from the v1 handshake.

Shared C++/C# golden fixtures must use synthetic tickets, not real credentials. Cover valid/invalid length, wrong state/version/purpose/audience, token expiry/replay, concurrent consumption and two-world lease races, stale generation and stale save, restart and DB outage, browser/native conformance, full snapshot-before-intent/delta, revocation and ownership. #25 owns numeric wire fixtures and byte estimates. #45 supplies semantics; draft does not change current codec or runtime.
