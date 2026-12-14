# Operator guide

## Runtime and architecture

Run one API process with PostgreSQL, writable private storage, FFmpeg and FFprobe. The API hosts the compiled SPA and the background worker. It applies EF Core migrations on startup. Use a backed-up, isolated database with reviewed migration privileges. The development web server proxies only /api to the API.

Identity, studios, memberships, access grants and email jobs have separate relational records. Each studio's workflow data is an aggregate stored as JSON in its PostgreSQL row. A revision GUID protects concurrent updates. IDs are resolved inside the authorized aggregate. The application validates related records and gallery membership. This differs from the proposed normalized tables and composite foreign keys. A large studio or frequent concurrent writes can hit contention and payload limits. Split these records and enforce database-level references before scaling. The UI still loads its whole authorized snapshot even though paginated reads exist.

### Package and configure

Run `bash infrastructure/package.sh` with .NET 10 and Node installed. Serve from `build/api` using `dotnet MediaFlow.Api.dll` behind a same-origin HTTPS gateway. Use Production, configure TLS, restrict request sizes and disable logging of recipient paths and query strings. Persist and protect ASP.NET Data Protection keys outside release directories. Keep the application directory private and persist .private separately even with S3 because it stages pending uploads. Configure values securely in the runtime environment.

| Setting | Use |
| --- | --- |
| DATABASE | Npgsql connection string. Required outside Development. Use TLS and a dedicated role. |
| PUBLIC_URL | External HTTPS origin without a trailing slash, used in emails. Required outside Development. |
| S3_URL, S3_KEY, S3_SECRET, S3_BUCKET, S3_REGION | Optional path-style S3 endpoint and dedicated bucket credentials. Defaults are bucket mediaflow and us-east-1. Create a private bucket first. Require HTTPS and block public access. Without S3_URL, files stay in .private. Never switch storage on existing data without migrating objects. |
| SMTP_HOST, SMTP_PORT, SMTP_USER, SMTP_PASSWORD, SMTP_FROM | STARTTLS submission with port 587 by default. Configure before registration if password reset is needed. Verify the sender and actual delivery. Without a host, jobs record SMTP disabled. Retry failed studio messages from Settings. Request a new reset after mail setup. |
| PLATFORM_KEY | Optional dedicated high-entropy operator key. When set, send it in X-Platform-Key to GET /ops/studios or POST /ops/studios/{id}?suspended=true or false. Keep these endpoints on a restricted admin network. They return no gallery content. |

Use GET /api/v1/health to verify database connectivity. Inspect worker warnings, storage consumption, SMTP failures and outstanding uploads separately. The development Compose credentials are local fixtures. The optional MinIO profile requires a registry with the referenced image available. The test profile runs Adobe S3Mock on loopback port 9090 with a temporary mediaflow bucket. Use a separate empty database and disposable test credentials for the mock. Its responses exercise the SDK and HTTP redirects. It cannot validate a cloud provider's access policies. Never expose the mock externally.

### API conventions

Development serves /openapi/v1.json. Use same-origin cookies, X-MediaFlow set to 1 on mutations and X-Studio set to an active ID returned by /api/v1/auth/me. Native image/video GETs can supply the studio ID in the studio query parameter. Authorization still checks membership. GET /api/v1/organizations/current returns the role-filtered workspace and revision. Send the revision in If-Match for changes and reload on 409. Manager lists accept /api/v1/records/{kind}?page=1&size=25. Supported sizes are 1–100.

Operations use named POST routes and a shared envelope with optional id, projectId, data and action-specific fields. See backend/tests/workflow.test.mjs for executable request examples. The OpenAPI snapshot describes this envelope. Its data field is polymorphic, and the API differs from the full nested REST design in the proposal.

The 2 GB per-studio development cap counts reserved uploads. The API receives signed, sequential chunks, checks offsets and sizes, stages files for the worker and expires abandoned uploads after 24 hours. The worker checks signatures and codecs, computes SHA-256, builds photo thumbnails and stores accepted media. This is application-mediated chunking. Direct browser-to-S3 multipart transfers and persistent resume after page reload are outstanding. Signed S3 reads expire after two minutes. A link revocation blocks new requests but cannot invalidate existing signed URLs or recalled copies. Disabling the download action cannot prevent a viewer from copying displayed content. Gallery expiry is at the end of the selected UTC date. Expiry does not erase stored files.

### Pilot release checklist

- [ ] Confirm Blaqeye participation, workflow, privacy notices, consent, ownership, hosting region, retention schedule and deletion process. Use only approved media.
- [ ] Set quotas and billing alarms from measured storage, processing and transfer costs. Choose a production bucket and verify TLS, policy, playback, range requests, backups and restoration.
- [ ] Verify SMTP delivery, invitation and reset emails, expiration, deactivation and notification retries. Protect logs, database dumps and keys.
- [ ] Independently review tenant access, operator permissions, API validation, rate limits and media handling. Isolate processing with resource limits. Test malformed media, interrupted transfers, job failures, expiry and concurrent changes. Add automatic retention cleanup once policy is agreed.
- [ ] Configure encrypted scheduled backups covering PostgreSQL, media and keys. Perform an isolated recovery exercise against the production-like stack. The local drill does not cover S3 or keys.
- [ ] Run one personal and one corporate project with Blaqeye. Record usability, delivery success, support time, costs and willingness to pay in the scorecard. Resolve critical issues before rollout.

No automated payment gateway, AI, native app, enterprise archive or advanced approval chain is included.
