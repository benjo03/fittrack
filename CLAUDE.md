# CLAUDE.md: FitTrack

## Project
FitTrack is a solo seminar project for Razvoj softvera II (FIT), author Benjamin Muratović, IB220324.
It connects workout logging, weight and calorie tracking and an explainable calorie recommender with personal trainers who sell training plans.
Roles: Admin (Flutter Windows desktop), Trainer and Client (Flutter Android mobile).
Backend: ASP.NET Core Web API (.NET 10), EF Core Code First, SQL Server (database `220324`), JWT, SignalR, RabbitMQ, separate Worker service, Docker Compose.
Payments go through `IPaymentService`: Stripe first, PayPal optional.
Sources of truth: `docs/SYLABUS.md` (rules, never edit), `docs/SYLABUS_CHECKLIST.md` (review list), `docs/FitTrack-projekat-sazetak.md` (scope), `docs/MASTER_PLAN.md` (steps), `docs/PROGRESS.md` (status).

## Working rules
1. Work one step at a time from `docs/MASTER_PLAN.md`. Before implementing a step, write an implementation plan for it (files, entities, endpoints, screens, checks) and wait for Benjamin's approval. Use `/plan-step N`.
2. After implementing: run `dotnet build`, `dotnet test` and `flutter analyze` for each touched app, stage with `git add -A`, run `/review-step N`, show the reviewer's report, then run the step's verify commands and show their raw output. A step is done only when the static verdict is `PASS (static)` and every `needs-runtime-evidence` item has shown output.
3. Update `docs/PROGRESS.md` after each step and make exactly one git commit per step: `Step N.M: <goal>`.
4. Do not add features, tables, endpoints, packages or screens that are not in the plan. If something seems missing or a rule conflicts with the plan, stop and ask.
5. Never commit secrets, `.env`, build outputs or keys. Never read or print `.env`; use `.env.example`.
6. Never leave template code (WeatherForecast, counter app), commented-out code, unused imports, `TODO` in code, `NotImplementedException` or "thinking out loud" comments.

## Language
- UI text, validation messages, notifications, emails and README.md: Bosnian.
- Code, identifiers, comments, commit messages and everything in `docs/` written by Claude: English.
- Naming: "unilateral" (`IsUnilateral`, `RepsLeft`, `RepsRight`), never "bilateral".

## Architecture (API)
- Controller -> Service -> DbContext. Controllers only bind, authorize and call one service method. No business logic or DbContext in controllers.
- Services that use DbContext are registered as Scoped. Register every service once; `UseCors`, `AddHttpContextAccessor`, `AddSwaggerGen` exactly once.
- Controllers accept request DTOs and return response DTOs, never entities. No `dynamic`. Model, DTO and request field names match (`MuscleGroupId` everywhere).
- No service calls another service's method that calls SaveChanges. Several `SaveChangesAsync` in one operation go in one explicit transaction.
- Custom exceptions (`NotFoundException`, `BusinessException`, `ForbiddenException`, `ConflictException`) mapped by one middleware to ProblemDetails. Never return stack traces or internal details; log them with `ILogger<T>`.
- async/await through the whole stack, async EF methods only. No `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, `Thread.Sleep`, `Task.Run` fire-and-forget.
- No N+1: use `Include`, projections, `GroupBy` or batch queries. Filter in the database. Aggregations in one `GroupBy` query. Mapping methods never query.
- Every list endpoint is paged: `PageSize` capped by `PagingConstants.MaxPageSize` (100). List DTOs carry no base64, blobs or PDFs; images are URLs.
- `IMemoryCache` for data read on every request (reference data, token version). `IHttpContextAccessor` via `ICurrentUserService`. `IHttpClientFactory` for HTTP. `using` for every disposable.
- `DateTime.UtcNow` everywhere. Never `DateTime.Now`.
- No magic numbers or strings: enums, `const` classes, options classes. Role names only in `AppRoles`.
- State changes (ClientPlan, TrainerVerification, WorkoutLog, Payment) only through their central state machine services, with audit (who, when, reason). No hard delete instead of a status change. Deletes blocked with a clear message when the record is in use.
- RabbitMQ: one singleton publisher connection; Worker uses `AsyncEventingBasicConsumer`, exponential backoff retry (1, 2, 4, 8 s), dead-letter queue, no empty catch blocks.

## Security
- JWT with signature, issuer, audience and lifetime validation. `[Authorize]` on every controller; `[AllowAnonymous]` only on login, register, forgot and reset password, and the Stripe webhook (verified by signature). The only other unauthenticated endpoint is `GET /health`, mapped as a plain health-check endpoint (no `[AllowAnonymous]` attribute, no global auth policy) that exposes no data.
- Admin endpoints use `[Authorize(Roles = AppRoles.Admin)]`. Role names in seed equal `AppRoles`.
- The current user's id comes only from the token (`ICurrentUserService.UserId`), never from route or body. Users change only their own data; Admin may change others.
- Register endpoints never accept a role. Login is a POST body. Logout invalidates the token on the server (token version claim).
- Passwords hashed with PBKDF2 (`Rfc2898DeriveBytes.Pbkdf2`, SHA-256, at least 210000 iterations, random salt, constants in `AuthConstants`), stored in `PasswordHash` and `PasswordSalt`, compared with `CryptographicOperations.FixedTimeEquals`. No built-in `PasswordHasher`. Same format in HasData and runtime seeder. Codes and tokens from `RandomNumberGenerator`; reset codes stored hashed, with expiry.
- Uploads: size limit, MIME type and magic-byte check, ownership check on upload and download. ChatHub checks conversation membership.
- Dev-only endpoints and Swagger only under `IsDevelopment()`.

## Configuration
- Every secret and setting lives in `.env` (see `.env.example`). Nothing in code or `appsettings.json` except logging defaults. Each value is defined once and bound to an options class, read once at startup, validated with `ValidateOnStart`.
- Flutter reads the API address only from `String.fromEnvironment('API_BASE_URL')` set by `--dart-define`. Android emulator uses `http://10.0.2.2:5000`, Windows uses `http://localhost:5000`. No https for the local API.
- Docker images use explicit version tags, never `latest`.

## UI (Flutter)
- Never show database IDs, also not in many-to-many views.
- Confirmation dialog before delete, payment, cancel, discard and any irreversible action.
- Unavailable actions are disabled with the reason shown (tooltip or helper text).
- Validation messages under the field, stating format and limits. Same validation on create and edit. Server validation messages are shown to the user, not a generic error.
- Dropdowns loaded from the API, date pickers for dates, switches or checkboxes for booleans. Concrete success messages.
- After saving: clear the form, or return to the list with the new record on top, without manual refresh.
- Back button and X close on forms. Images next to names on lists, at most 50% of a form.
- A form does not open when its preconditions are missing (empty FK table) and says why.
- HTTP 401 logs out and redirects to login. Parallel calls with `Future.wait`. No base64 decoding in `build`.
- Shared code (API client, models, auth, validators, theme) lives once in `apps/fittrack_shared`.

## Commands
- API build/test: `dotnet build FitTrack.sln` and `dotnet test FitTrack.sln`
- Stack: `docker compose up -d --build`, logs: `docker compose logs -f api worker`
- Migration: `dotnet ef migrations add <Name> -p src/FitTrack.Api -o Data/Migrations`
- Flutter: `flutter analyze` in `apps/fittrack_desktop` and `apps/fittrack_mobile`

@docs/DESIGN.md
