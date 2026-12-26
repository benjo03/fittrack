# FitTrack: Master plan

Seminar project for Razvoj softvera II. Solo, target about 4 weeks (28 working days) including 5 to 7 days of release preparation.

Sources of truth: `docs/SYLABUS.md` (rules), `docs/SYLABUS_CHECKLIST.md` (section letters A to M used below), `docs/FitTrack-projekat-sazetak.md` (scope). Status of every step is tracked in `docs/PROGRESS.md`.

## How to use this plan

- Steps are done strictly in order unless the dependency table says two steps can run in parallel.
- Every step is one implementation prompt (half a day to one day). Flow per step: `/plan-step N` -> Benjamin approves -> implement -> build, test, verify -> `git add -A` -> `/review-step N` -> fix -> update PROGRESS.md -> one commit `Step N: <goal>`.
- Every step ends with something that builds and runs through `docker compose up`.
- "Checklist" names the SYLABUS_CHECKLIST sections the step must pass. Sections A, B, D and E apply to every step that touches the API; the list names the ones the step changes most.
- A day is one focused working day.

## 1. Repository layout

```
fittrack/
├── CLAUDE.md
├── README.md                         (Bosnian)
├── .gitignore
├── .env.example                      (.env is never committed)
├── docker-compose.yml                (step 1.1)
├── FitTrack.sln                      (step 1.1)
├── recommender-dokumentacija.md      (step 6.2, Bosnian)
├── .claude/
│   ├── settings.json                 (blocks reading .env)
│   ├── commands/plan-step.md
│   ├── commands/review-step.md
│   └── agents/step-reviewer.md
├── docs/
│   ├── MASTER_PLAN.md
│   ├── PROGRESS.md
│   ├── SETUP.md
│   ├── SYLABUS.md
│   ├── SYLABUS_CHECKLIST.md
│   └── FitTrack-projekat-sazetak.md
├── src/
│   ├── FitTrack.Api/                 (Web API, SignalR hubs, EF Core, services, seeding, Dockerfile)
│   │   ├── Controllers/
│   │   ├── Hubs/
│   │   ├── Services/                 (one folder per feature: interface + implementation)
│   │   ├── Data/                     (DbContext, Configurations/, Migrations/, Seeding/)
│   │   ├── Entities/
│   │   ├── Dtos/                     (Requests/ and Responses/ per feature)
│   │   ├── Exceptions/
│   │   ├── Middleware/
│   │   ├── Options/                  (strongly typed config bound from .env)
│   │   ├── Constants/                (AppRoles, PagingConstants, ...)
│   │   ├── SeedData/Images/
│   │   ├── SeedData/Recommender/     (training-data.csv, step 6.2; saved model lives in the `models` Docker volume)
│   │   └── Dockerfile
│   ├── FitTrack.Worker/              (RabbitMQ consumer, SMTP sender, Dockerfile)
│   └── FitTrack.Contracts/           (RabbitMQ message records and queue names shared by Api and Worker)
├── tests/
│   └── FitTrack.Api.Tests/           (xUnit: state machines, validation rules, recommender (ML.NET), records)
└── apps/
    ├── fittrack_shared/              (Dart package: API client, models, auth, 401 handling, validators, theme, common widgets)
    ├── fittrack_desktop/             (Flutter Windows, Admin)
    └── fittrack_mobile/              (Flutter Android, Trainer and Client)
```

Why a shared Dart package: the sylabus forbids keeping the same classes in two places (8.1, DRY). Desktop and mobile both use it through a path dependency.

## 2. Data model (created in step 1.2, one initial migration)

All FKs configured in EF configurations, `DeleteBehavior.Restrict` unless a cascade is clearly safe (plan children, workout children). Required fields NOT NULL and matching required UI fields. Enums stored as int with C# enums, never magic numbers.

### Main tables (20, minimum is 10)

| # | Table | Key fields |
|---|---|---|
| 1 | Users | Username (unique), Email (unique), PasswordHash, PasswordSalt, FirstName, LastName, PhoneNumber, RoleId, Gender, DateOfBirth, **HeightCm**, Bio, ProfileImagePath, TokenVersion, IsActive, CreatedAt |
| 2 | TrainerVerifications | TrainerId, Status (Pending/Verified/Rejected), SubmittedAt, ReviewedById, ReviewedAt, RejectionReason |
| 3 | Plans | TrainerId (nullable since 3.6), OwnerClientId (nullable, added in 3.6), Name, Description, SplitTypeId, DurationWeeks (nullable since 3.6), Price, ImagePath, IsTemplate, SourcePlanId (self FK, personal copy), IsPublished, IsDeleted, CreatedAt |
| 4 | PlanWorkouts | PlanId, Name, Order |
| 5 | PlanExercises | PlanWorkoutId, ExerciseId, Order |
| 6 | PlanExerciseSets | PlanExerciseId, Order, **SetType**, TargetReps (one number, per side when unilateral), TargetRepsMax (nullable upper limit; null means a fixed number, `TargetReps` is then the only value; check `TargetRepsMax IS NULL OR TargetRepsMax >= TargetReps`, added in 3.2a), TargetRir, **IsUnilateral** |
| 7 | ClientPlans | ClientId, PlanId, PersonalPlanId, Status (Pending/Confirmed/Cancelled/Completed), StartDate, EndDate, CancellationReason, CancelledById, CancelledAt, ApprovedById, ApprovedAt, CompletedAt, CreatedAt. Filtered unique index (ClientId, PlanId) where Status in (Pending, Confirmed) |
| 8 | ClientPlanStatusChanges | ClientPlanId, FromStatus, ToStatus, ChangedById, ChangedAt, Reason (audit trail) |
| 9 | Payments | ClientPlanId, Amount, Currency, Status (Pending/Completed/Failed/Refunded), **Provider** (Stripe/PayPal), **ExternalPaymentId** (unique), **ExternalRefundId**, RefundedAmount, CreatedAt, PaidAt, RefundedAt |
| 10 | WorkoutLogs | UserId, ClientPlanId, PlanWorkoutId, Name, **Status** (InProgress/Completed/Discarded), **StartedAt** (server UTC), **EndedAt**, **OriginalEndedAt**, **EndAdjustedAt**, CreatedAt. Filtered unique index (UserId) where Status = InProgress |
| 11 | WorkoutLogExercises | WorkoutLogId, ExerciseId, Order |
| 12 | WorkoutSets (entity `WorkoutSet`) | WorkoutLogExerciseId, Order, **SetType** (Normal/WarmUp), WeightKg, Reps, **IsUnilateral**, **RepsLeft**, **RepsRight**, Rir, **CompletedAt**. Check constraint: unilateral -> RepsLeft >= 1 and RepsRight >= 1; not unilateral -> RepsLeft and RepsRight are NULL |
| 13 | HealthLogs | UserId, Date, WeightKg, CaloriesKcal. Unique (UserId, Date) |
| 14 | UserGoals | UserId, GoalType (Lose/Maintain/Gain), IsCurrent, CreatedAt |
| 15 | CalorieRecommendations | UserId, RecommendedCalories, MaintenanceCalories, GoalType, Phase, Explanation, DataPointsUsed, GeneratedAt |
| 16 | Messages | ClientPlanId, SenderId, Content, SentAt, ReadAt |
| 17 | Reviews | ClientPlanId (unique), Rating (1-5), Comment, CreatedAt |
| 18 | **Notifications** | UserId, Type, Title, Body, IsRead, CreatedAt, ReadAt |
| 19 | **News** | Title, Content, ImagePath, PublishedAt, CreatedById |
| 20 | PasswordResetCodes | UserId, CodeHash, ExpiresAt, UsedAt, CreatedAt |

### Reference tables

Roles (seeded, names equal `AppRoles`, read-only), MuscleGroups, EquipmentTypes, SplitTypes, Exercises (Name, MuscleGroupId, EquipmentTypeId, Description, ImagePath, IsCustom, CreatedById, IsDeleted).

The 10-table minimum is met twice over even if borderline tables (PlanExerciseSets, ClientPlanStatusChanges, PasswordResetCodes) are not counted. Every table has a feature that writes and reads it.

### Model decisions

- Trainer edits a client's plan on a **personal copy**: when a ClientPlan is confirmed, the catalog plan is deep-copied into a new Plan (`IsTemplate = false`, `SourcePlanId` = original) and linked as `PersonalPlanId`. Edits never touch the catalog plan.
- A client's **own plan** (step 3.6) is a Plan with `TrainerId = null` and `OwnerClientId` = the client. It is never a template, never published, has price 0 and no ClientPlan. The check constraint `CK_Plans_Owner` allows exactly two shapes: a trainer plan (`TrainerId` set, `OwnerClientId` null, `DurationWeeks` set) or an own plan (`TrainerId` null, `OwnerClientId` set, `IsTemplate = 0`, `IsPublished = 0`, `Price = 0`, `SourcePlanId` null). A workout starts from it through `WorkoutLog.PlanWorkoutId` with `ClientPlanId` null.
- Logout invalidation: `TokenVersion` on Users, written into the JWT; logout increments it; each request compares it through `IMemoryCache`.
- The set entity is named `WorkoutSet` (table `WorkoutSets`), not `Set`, to avoid a clash with `DbContext.Set<T>()`.
- Unilateral: `Reps` is used when not unilateral, `RepsLeft`/`RepsRight` when unilateral. Weight is one value per set. Volume = weight x (RepsLeft + RepsRight). Records use the best single side.
- Warm-up sets (`SetType.WarmUp`) are excluded from volume, records and previous-performance comparison.
- Only Completed workouts count for history statistics, records and the recommender activity factor. Discarded workouts stay in the database but are never shown in history.

## 3. Phases and steps

### Phase 0: Setup (0.5 day)

**0.1 Repository and machine setup**
- Claude (done in the planning thread): CLAUDE.md, README.md skeleton, .gitignore, .env.example, docs/MASTER_PLAN.md, docs/PROGRESS.md, docs/SETUP.md, .claude helpers.
- Benjamin by hand: install and check tools (docs/SETUP.md section 1), prepare accounts and keys (section 2), create `.env` from `.env.example`, `git init`, first commit, public GitHub repository, enable release immutability (section 3), send the professor the PayPal question (section 6 below). The ML.NET question is answered: required (2026-12-19).
- Checklist: B, M (gitignore, public repo, immutability)
- Done when: repo is on GitHub, public, immutability is on, `.env` exists locally and is ignored (`git check-ignore .env` prints `.env`).
- Verify: `git status` clean, `git check-ignore -v .env`, GitHub Settings shows "Enable release immutability" checked.

### Phase 1: Foundation (5.75 days)

Everything later steps rely on: compose, config, layering, full data model, auth, seed, worker, Flutter shells.

**1.1 Solution skeleton and Docker Compose** (0.5 day)
- Goal: empty but running stack with no template leftovers.
- Backend: `FitTrack.sln` with Api, Worker, Contracts, Api.Tests. Options classes for every `.env` value with `ValidateOnStart`. Dockerfiles for Api and Worker (multi-stage, pinned SDK and runtime tags). `docker-compose.yml`: sqlserver, rabbitmq (management image), api, worker; explicit version tags; one network; healthchecks; `depends_on: condition: service_healthy`; volumes for database and uploads; `env_file: .env`. `GET /health` used by the compose healthcheck.
- DB: none yet.
- Checklist: A, B, D (no template code, CORS once, Program.cs no duplicates)
- Done when: `docker compose up -d --build` starts all 4 containers healthy without any code change; no `latest` tag anywhere.
- Verify: `docker compose ps`, `curl http://localhost:5000/health`, `grep -rn "latest" docker-compose.yml src/*/Dockerfile` prints nothing. The API container receives a resolved connection string (no literal `${...}`), checked with the password masked: `docker compose exec api printenv DB_CONNECTION_STRING | sed 's/Password=[^;]*/Password=***/'` must show `Database=220324` and `Password=***`. If Compose does not interpolate inside `env_file`, write the full connection string in `.env.example` instead.

**1.2 Full data model and initial migration** (1 day)
- Goal: every must-have and should-have table exists so later steps rarely need migrations.
- Backend: all entities and configurations from section 2, enums, check constraint on WorkoutSets, filtered unique indexes, delete behaviours, migration `InitialCreate`, migrations applied on API startup with retry until SQL Server is ready.
- DB: database `220324` with all tables.
- Checklist: C, D (enums, no magic numbers)
- Done when: fresh `docker compose down -v && docker compose up -d --build` creates database `220324` with all 25 tables from section 2 (20 main including `WorkoutSets`, 5 reference) plus `__EFMigrationsHistory`.
- Verify: `docker compose exec sqlserver /opt/mssql-tools18/bin/sqlcmd ... -Q "SELECT name FROM [220324].sys.tables"`; insert of an invalid unilateral row into `WorkoutSets` fails on the check constraint.

**1.3 API cross-cutting base** (0.5 day)
- Goal: shared plumbing every feature uses.
- Backend: custom exceptions + exception middleware returning ProblemDetails (never a stack trace or internal detail in any environment, log only), validation error format (field -> messages), `PagedRequest`/`PagedResult<T>` with `PagingConstants.MaxPageSize = 100`, `ICurrentUserService` over `IHttpContextAccessor`, structured `ILogger<T>` logging with request id, CORS from `CORS_ALLOWED_ORIGINS`, Swagger only in Development, `IMemoryCache` registration.
- Checklist: D
- Done when: a request with `pageSize=1000` is capped at 100; an unknown route returns ProblemDetails; logs show method, path, status and duration.
- Verify: `dotnet test` (paging and middleware unit tests), curl checks.

**1.4 Authentication and authorization** (1 day)
- Goal: secure login for all three roles.
- Backend: `AppRoles` static class, `POST /auth/register/client`, `POST /auth/register/trainer` (creates TrainerVerification Pending; no role field accepted), `POST /auth/login` (body), `POST /auth/logout` (increments TokenVersion), `GET/PUT /users/me`, `PUT /users/me/password` (old password required), JWT with full validation and TokenVersion check in `OnTokenValidated` (also for SignalR `access_token`). PBKDF2 via `Rfc2898DeriveBytes.Pbkdf2` (SHA-256, at least 210000 iterations, random salt). Idempotent role seeder (roles only; 1.5 extends it). Unverified trainers can log in; the trainer-only guard comes in 3.1.
- DB: migration adding `Users.PasswordSalt`.
- Checklist: E, F (server validation, email/phone format), D
- Done when: token works, logout makes the same token return 401, register ignores any role in the body.
- Verify: curl/Swagger: login -> call `/users/me` -> logout -> same call returns 401; unit tests for password and token services.

**1.5 Base seed** (0.5 day)
- Goal: test data for every role from the first run.
- Backend: idempotent runtime seeder (single hashing format), roles, users `desktop`, `admin` (Admin), `mobile`, `client` (Client), `trainer` (Trainer, Verified), extra trainers (Pending, Rejected) and clients, reference data, 40+ exercises with images copied from `SeedData/Images` into the uploads volume. Feature steps extend the seed with their own data.
- Checklist: C (seed consistent, enough records, images), E (credentials table)
- Done when: fresh volume -> all README accounts log in with `test`, except `client4`, which is seeded deactivated to demonstrate user management and is refused.
- Verify: login for each README account; `SELECT COUNT(*)` per table.

**1.6 Worker, RabbitMQ and password reset** (0.5 day)
- Goal: the second service does real work (email) from day 3.
- Backend: `FitTrack.Contracts.EmailMessage`, singleton publisher in the API, Worker with `AsyncEventingBasicConsumer`, manual ack, retry with exponential backoff (1, 2, 4, 8 s) then dead-letter queue, SMTP sending with MailKit, logs for every failure. `POST /auth/forgot-password` (6-digit code from `RandomNumberGenerator`, stored hashed, expiry from config, same response whether or not the email exists), `POST /auth/reset-password`.
- Checklist: A (worker, retry, singleton), E (reset codes), B
- Done when: forgot-password sends a real email through the Worker; stopping SMTP shows retries and a dead-letter entry in the logs.
- Verify: `docker compose logs worker`, real inbox, RabbitMQ management UI queue counters.

**1.7 Flutter shared package and desktop shell** (1 day)
- Goal: desktop admin can log in and log out against the real API.
- Client: `fittrack_shared` (API client reading `String.fromEnvironment('API_BASE_URL')`, auth token storage, 401 -> logout and redirect, error parsing that shows server validation messages, paged list helper, validators, confirm dialog, disabled-with-reason button, shared theme from `docs/DESIGN.md` with primary blue `#415F91`, bundled Poppins and Inter fonts). `fittrack_desktop`: login (Admin role only), navigation shell with Back and X, logout.
- Checklist: B (dart-define), F, H (401), G
- Done when: `flutter run -d windows --dart-define=API_BASE_URL=http://localhost:5000` logs in as `desktop`; non-admin login is refused with a clear message.
- Verify: `flutter analyze` in both packages, manual run.

**1.8 Mobile shell and account screens** (0.5 day)
- Goal: trainer and client can register, log in, reset password.
- Client: `fittrack_mobile` with role-based navigation (Trainer, Client), login, register as client or trainer, forgot and reset password, logout, trainer "awaiting verification" state.
- Checklist: H (reset password, 401), F, B (10.0.2.2)
- Done when: on the AVD with `API_BASE_URL=http://10.0.2.2:5000` all flows work end to end, including the reset email.
- Verify: manual AVD run, `flutter analyze`.

**1.9 ML.NET runtime check** (0.25 day)
- Goal: prove that Microsoft.ML builds, trains, predicts and saves a model inside the API container, before the recommender depends on it (decided 2026-12-19: the professor requires ML.NET).
- Backend: add the `Microsoft.ML` package to `FitTrack.Api`. `Services/Recommender/MlRuntimeCheck` trains a tiny regression on about 30 fixed in-memory rows, predicts one value, saves and reloads the model in a temporary file, and computes feature contributions. It runs once at API startup in a background-safe way and logs one line. It must never stop the API from starting: on any failure it logs one clear error (`ILogger<T>`, no empty catch) and startup continues. It trains only this tiny in-memory model on each start and never retrains the real recommender model. The real guard is an xUnit test with the same logic on the host (`dotnet test` fails if ML.NET breaks).
- Docker: try the current Alpine images first. Expected result: the Microsoft.ML native libraries are glibc builds and fail on Alpine (musl). If the check fails there, move the Api Dockerfile (`build` and `final` stage) to pinned Debian slim tags (`sdk` and `aspnet`, no `latest`), drop the `apk add icu-libs` and `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT` lines (Debian images ship ICU), keep the uploads ownership step. The Worker does not use ML.NET and stays on Alpine. Docker Desktop must be running.
- Checklist: A, B, D
- Done when: `docker compose up -d --build` starts all 4 containers healthy and the API log shows the check passing; the xUnit test passes.
- Verify: `docker compose logs api | grep -i "ML.NET"` shows the pass line with the predicted value, `dotnet test`, `docker compose exec api ls /app` shows the native libraries, `docker compose ps`.

### Phase 2: Admin core (2.5 days)

**2.1 Reference data CRUD** (0.5 day)
- Goal: admin manages muscle groups, equipment types and split types.
- Backend: paged and searchable CRUD endpoints (Admin only for writes), unique names, delete blocked when in use with a message naming the usage. Also builds the generic reference-data service base for simple lookups (moved here from 1.3, approved by Benjamin because it has no consumer before this step) and uses `IMemoryCache` for the reference data.
- Desktop: one reusable reference-data screen with search, add/edit dialog, delete with confirmation, disabled delete with reason.
- Checklist: C (delete blocking), D, F, G (CRUD for all reference data, search parameter)
- Done when: all three tables manageable; deleting a used muscle group shows why it is blocked.
- Verify: endpoint calls with Admin and Client tokens (Client gets 403 on writes), desktop manual check.

**2.2 Exercises with images** (1 day)
- Goal: exercise catalog managed on desktop, custom exercises ready for mobile.
- Backend: exercises CRUD with filters (name, muscle group, equipment), visibility filter `IsCustom = false OR CreatedById = currentUser`, soft delete blocked when used in an active plan, image upload endpoint (size, MIME, magic bytes), authorized image download endpoint.
- Desktop: exercise list with image, search and filters, add/edit form with image picker (image at most 50% of the form), delete with confirmation and disabled reason.
- Checklist: C, D, E (upload checks, ownership), F, G
- Done when: admin adds an exercise with an image and sees it on top of the list without refresh; a renamed `.exe` as `.png` is rejected.
- Verify: curl upload of a fake image -> 400; desktop manual check.

**2.3 Trainer verification and user management** (1 day)
- Goal: admin verifies trainers and manages users.
- Backend: TrainerVerification state machine (Pending -> Verified/Rejected, rejection requires reason, reviewer and time stored), email to trainer through the Worker, users list with search and role filter, admin user edit without password, admin password change without old password, activate/deactivate.
- Desktop: verification screen with Pending/Verified/Rejected tabs and reason dialog, users list and edit form with "Izmijeni lozinku" toggle.
- Checklist: I (state machine, audit, rejection reason), F (password rules), G, E
- Done when: rejecting without reason is refused by the server; verified trainer can create plans afterwards; email received.
- Verify: unit tests for allowed and forbidden transitions, endpoint calls, desktop check.

### Phase 3: Plans, purchase and own plans (6.25 days)

**3.1 Plans API** (0.5 day)
- Goal: trainers create and maintain plans.
- Backend: verified-trainer guard (moved here from 1.4: unverified or rejected trainers get a clear business error). Plan CRUD for verified trainers (owner only), nested workouts, exercises and sets (SetType, TargetReps, TargetRir, IsUnilateral), reorder, publish/unpublish, soft delete blocked while a ClientPlan is active. Catalog endpoint for clients: filter by split type, duration, price range; sort by rating, price, newest; paged; average rating in the DTO.
- Checklist: D (N+1, paging), E (ownership), C, F
- Done when: a full plan is created with one request and read back in order; another trainer gets 403.
- Verify: tests for ownership and ordering, endpoint calls.

**3.2a Plan set rep ranges (API)** (0.5 day, added 2026-12-20 with the plan builder redesign)
- Goal: a set target is a rep range, not only a fixed number.
- Backend: nullable `PlanExerciseSet.TargetRepsMax` (`TargetReps` stays the lower limit; null means a fixed number), check constraint `TargetRepsMax IS NULL OR TargetRepsMax >= TargetReps`, migration, request and response DTO field, validation with Bosnian messages (1 to 100, not below the lower limit, reported under `targetRepsMax`), service and mapping, seed plans with ranges.
- Checklist: C (check constraint, migration), D, F
- Done when: a range is saved and read back; an upper limit below the lower one or outside 1 to 100 is refused under its field; the 3.1 tests stay green.
- Verify: unit tests, model check test, `/plan-catalog` call with a ranged set.

**3.2 Mobile trainer plan builder** (1.5 days)
- Goal: trainer builds a plan on the phone.
- Mobile: my plans list with search, plan editor with two tabs ("Osnovno": name, description, split type, weeks, price; "Treninzi": workouts, exercises, sets). Errors, also from the server, show which tab they belong to and saving works from either tab. Exercise card with image, name and a menu (move up, move down, unilateral for all sets, remove); one compact row per set (tap the number to switch warm-up and normal, reps from and to, RIR); swipe left removes a set with an undo snackbar instead of a confirmation (a set exists only in the unsaved draft; workout, exercise and plan deletes keep their confirmation dialogs); drag reordering by long press with menu items and Semantics actions as the accessible fallback; limits 7, 15 and 10 with visible reasons; publish toggle; delete with confirmation. The set row is a reusable widget in `fittrack_shared` for step 5.2.
- Checklist: F, H, G-like search on lists
- Done when: trainer creates and publishes a plan on the AVD; it appears in the catalog.
- Verify: manual AVD run.

**3.3 Mobile plan catalog and details** (0.5 day)
- Goal: client browses plans (master-details).
- Mobile: catalog with split type, duration and price filters, rating and sort; plan details with workouts and exercises (master-details); reps shown as a range "8-12" when `TargetRepsMax` is set; trainer profile with rating.
- Checklist: H (overview, details, master-details), F
- Done when: filters work against the server; no IDs visible.
- Verify: manual AVD run.

**3.4 Payments with Stripe behind IPaymentService** (1 day)
- Goal: client buys a plan with a real Stripe sandbox payment.
- Backend: `IPaymentService` with `StripePaymentService`. `POST /client-plans` creates ClientPlan Pending and Payment Pending; amount taken from the plan in the database; refused if an open or completed payment or an active ClientPlan for the same plan exists. PaymentIntent created server side. Confirmation is server side and idempotent through two paths: `POST /payments/{id}/verify` (server retrieves the PaymentIntent from Stripe, works on a clean machine without Stripe CLI) and the signed webhook `payment_intent.succeeded`. `IsPaid` in DTOs. Notification rows are written later in 4.1; this step publishes a receipt email.
- Mobile: buy button with confirmation dialog, Stripe PaymentSheet, "Plaćeno" state, buy button hidden for paid plans.
- Checklist: J, I (duplicates), E
- Done when: test card 4242 pays, payment becomes Completed exactly once even if verify and webhook both arrive.
- Verify: tests for idempotency and double-purchase refusal; Stripe dashboard shows the payment; repeated verify call changes nothing.

**3.5 ClientPlan state machine, cancel and refund** (1 day)
- Goal: the full business flow with audit.
- Backend: central `ClientPlanStateMachine`: Pending -> Confirmed (trainer accepts, personal plan copy created with every set field including `TargetRepsMax`) | Cancelled (trainer rejects with reason, client or admin cancels with reason). Confirmed -> Cancelled (client or admin, reason) | Completed (trainer or client, only after EndDate). Every cancel of a paid plan refunds the actually charged amount through `IPaymentService` in the same transaction scope; ClientPlanStatusChanges row for every transition; emails through the Worker.
- Mobile: client "Moji planovi" with status and cancel dialog (reason); trainer "Zahtjevi" with accept and reject (reason).
- Desktop: client plans list with search by client, trainer, status; admin cancel with reason; status history view.
- Checklist: I, J (refund), F, G
- Done when: reject refunds in Stripe and shows Cancelled; forbidden transitions return 400 with a clear message.
- Verify: unit tests for the transition table, Stripe dashboard refund, manual checks on both apps.

**3.6 Client's own plans** (1.25 days, added 2026-12-20, **voluntary extra: not required by the syllabus**)
- Goal: a client builds personal plans for themselves, never in the marketplace, with no price and no publishing.
- Backend: migration making `Plan.TrainerId` nullable, adding `Plan.OwnerClientId` (nullable FK to Users, restrict, indexed) and making `DurationWeeks` nullable; check constraint `CK_Plans_Owner` as in the model decisions (a trainer plan has a trainer and a duration, an own plan has an owner and is never a template, never published, price 0). `PersonalPlansController` (`/personal-plans`, role Client only) and `IPersonalPlanService`: create, list (paged, search), get, update and delete of the client's own plans, owner is always the token user, another client's plan is 404. The nested request, validation and ordering of 3.1 are reused through one shared mapper; no price, no publish, no verified-trainer guard. Exercises: catalog exercises and the client's own custom exercises. Limits from `PlanLimits` plus `MaxPersonalPlans = 20` (the 21st is refused with a clear message). Delete is a soft delete, blocked with 409 while a WorkoutLog InProgress uses the plan. Admin cannot read personal plans: `GET /plans/{id}` and every Admin list keep returning only trainer plans (own plans are 404 for Admin).
- Mobile: plan builder from 3.2 in personal mode (tab "Osnovno" has name, description and split type, and hides weeks, price and the publish switch; "Treninzi" is unchanged), `PersonalPlanService` in `fittrack_shared`; tab "Vlastiti" next to "Kupljeni" in "Moji planovi" (from 3.5) with search, "Novi plan", edit and delete with confirmation.
- Checklist: C (migration, constraint), D, E (ownership), F, H
- Done when: a client creates, edits and deletes an own plan; it appears in no catalog, trainer profile count, trainer or admin view.
- Verify: tests for ownership, `CK_Plans_Owner` (both shapes and the forbidden ones), the 20-plan cap and **marketplace leak** (an own plan is absent from `/plan-catalog`, `/plans/{id}` for other clients, trainers and Admin, and from the trainer profile counts); manual AVD run.
- Dependencies: 3.2, 3.5. If the overrun becomes a problem, 3.6 is the first thing dropped from Phases 1 to 8 (see section 5).

### Phase 4: Notifications, chat, news (3.0 days)

**4.1 Notifications with SignalR** (1 day)
- Goal: read/unread notifications for every relevant event, refreshed live.
- Backend: `INotificationService` writing Notification rows and pushing through `NotificationHub` (user group from the token). Hook into all existing events: purchase (trainer), payment completed (client), confirm, reject, cancel, refund, trainer verification result. Paged list, unread count, mark read, mark all read.
- Mobile and desktop: bell with unread badge updated live, list, mark read.
- Checklist: K, C (Notifications table), E
- Done when: trainer confirms on one emulator and the client badge updates without refresh.
- Verify: two clients side by side; endpoint calls.

**4.1a Notification links** (0.5 day, added 2026-12-20, **not required by the syllabus**: checklist K asks for notifications, not for navigation from them)
- Goal: tapping a notification opens the screen it is about and singles out the item.
- Backend: **one migration is needed** (`AddNotificationTargetId`): a nullable int `TargetId` on `Notifications`, with no foreign key because what it points at depends on the notification type. It is returned in `NotificationResponse`. `INotificationService.Stage` gets an optional target id and the existing events pass it: the ClientPlan id for purchase, payment, confirm, reject, cancel and refund; the TrainerVerification id for the admin event "Novi trener čeka verifikaciju."; none for the verification result. Rows written before this step have no target and just open the screen without singling anything out.
- Shared (`fittrack_shared`): one generic resolver from notification type plus target id to a destination, used by both apps. Step 4.2 reuses it unchanged for "new message" (target id = the ClientPlan of the conversation). Tapping marks the notification as read first, then navigates.
- Destinations: admin, "Novi trener čeka verifikaciju." opens "Verifikacija trenera" with that request selected or highlighted. Trainer, a new paid request opens "Zahtjevi" on that request; the verification result opens the trainer's profile or home screen (the step plan picks one). Client, confirmed, rejected, cancelled, refunded and payment notifications open that plan in "Moji planovi".
- A target that no longer exists (or is not the user's) shows a clear Bosnian message, not an error screen, and the list stays where it was. The existing ownership checks of the destination calls are not relaxed.
- Open point for `/plan-step 4.1a`: how a screen singles out an item that is not on its first page (a get-by-id call or a filter). No endpoint beyond that is assumed.
- Checklist: K, E (ownership of the destination), F
- Done when: from the bell, each notification type listed above opens its screen with the item singled out, and a deleted or foreign target gives the message; the notification is read afterwards.
- Verify: unit tests for the resolver and for `TargetId` in the DTO and the staged rows; migration applied on a database filled by the previous build; manual check on the emulator and the Windows desktop.
- Dependencies: 4.1, 3.5, 2.3. Step 4.2 depends on it.

**4.2 Chat** (1 day)
- Goal: client and trainer talk in the context of a ClientPlan.
- Backend: `ChatHub` checks that the user is the client or the plan's trainer; paged message history; mark as read; notification for a new message (type `NewMessage`, opened through the link logic of 4.1a).
- Mobile: conversation list per ClientPlan with unread indicator, chat screen.
- Checklist: E (hub membership), K, D
- Done when: messages arrive live; a third user cannot join the conversation (hub rejects).
- Verify: manual two-emulator check, hub membership unit test.

**4.3 News** (0.5 day)
- Goal: admin publishes news with image, users read them.
- Backend: News CRUD (Admin writes), paged list without large data, details endpoint.
- Desktop: news list with search, form with image and date-time picker.
- Mobile: news list with image and date, details.
- Checklist: K (news), G, F
- Done when: new item appears on mobile with image and date.
- Verify: manual.

### Phase 5: Workout logging (4.5 to 4.75 days)

Includes the base of should-have 1 (StartedAt/EndedAt, statuses, one active workout), because the logging model is built on it.

**5.1 Workouts API** (1 day)
- Goal: server side of an active workout.
- Backend: start (empty, or from a plan workout of a Confirmed ClientPlan, or from a plan workout of one of the client's own personal plans from 3.6 (`OwnerClientId` = token user, `ClientPlanId` stays null); a plan workout of anyone else's plan is refused; the plan set targets, including `TargetRepsMax`, are returned with the started workout; StartedAt = UtcNow; second active workout refused, unique index violation mapped to a conflict message), get active, add/remove/reorder exercises, add/update/remove sets, complete set (CompletedAt), finish (EndedAt validated: after StartedAt, not in the future, not before last set CompletedAt), discard (status, not delete), create custom exercise (visible only to its creator).
- Checklist: D, E (ownership), F, I-like status rules
- Done when: one active workout per user enforced by service and index; invalid EndedAt refused with clear messages.
- Verify: unit tests for EndedAt rules and the single-active rule, endpoint calls.

**5.2 Mobile active workout** (1 day)
- Goal: client logs a workout on the phone.
- Backend (added at approval, 2026-12-21; the step first said "no API change"): `GET /client-plans/{id}` carries `Workouts` (id, name, exercise count) of the personal copy, only for the owning client and only while the ClientPlan is Confirmed; empty for everyone else and for other statuses, other clients still get 404. No migration. API tests for owner, other client, trainer, admin and status.
- Mobile: start from plan or empty (the plan list has two sections: "Kupljeni" Confirmed plans and "Vlastiti" own plans; the entry is a card on Početna, no fifth tab), elapsed timer from StartedAt, set rows (weight, reps, RIR, complete checkbox) built on the shared set row from 3.2, plan targets shown as a range "8-12" when `TargetRepsMax` is set, add exercises including custom, local rest timer (default 90 s, choices 60, 90, 120, 180, haptic buzz at zero, no background notification), reordering of exercises during the workout (session only, never changes the plan), finish and discard with confirmation dialogs, resume active workout after app restart (the server is the source of truth).
- Checklist: F, H
- Done when: a full workout is logged and finished on the AVD.
- Verify: manual AVD run.

**5.2a Optional rest timer** (0.25 day, added 2026-12-23, to be done before Phase 9)
- Goal: the rest timer runs only for a client who wants it.
- Backend: none.
- Mobile: a switch on the active workout screen turns the local rest timer from 5.2 on or off, default off. The choice is stored on the device only, in the existing local storage (`flutter_secure_storage`, already used by `fittrack_shared`); no server change and no new package. When off there is no timer and no haptic buzz; when on, the choices (60, 90, 120, 180 s, default 90) work as in 5.2 (added at approval: the chosen duration is also saved on the device; invalid stored values fall back to 90 s).
- Checklist: H
- Done when: a new install shows no rest timer after a completed set; after the switch is turned on the timer works and the switch is still on after an app restart.
- Verify: tests that the switch is off by default, that it persists across restarts, and that the timer and buzz happen only when it is on; manual AVD run.
- Dependencies: 5.2.

**5.2b Active workout bar** (0.5 day, added 2026-12-24)
Mobile, client app only. While a workout is in progress, a bar above the bottom navigation on every client tab shows a green dot, "Trening", the live elapsed time since the start (updates every second) and the current exercise: the first exercise with an unfinished set, otherwise the last one. It is hidden on the active workout screen itself. Tapping it opens the workout exactly like "Nastavi trening" (the workout is read again, so the forgotten-workout prompt from 9.1 still appears). There is no discard button on the bar. The state is read after login and when the app returns from the background, refreshed after start, finish, discard and when returning from the workout screen, and cleared on logout. No API, migration or package change.
- Note, changed at approval: the current exercise is the exercise of the latest completed set (the first one when none is completed); the dot uses the theme primary color.
- Checklist: F
- Verify: widget tests (shown and hidden, tap opens the workout, time updates, exercise choice, hidden on the workout screen, cleared on logout); manual check on the emulator.

**5.3 Workout history (master-details)** (0.5 day)
- Goal: client sees and edits past workouts.
- Backend: paged history of Completed workouts with date filter, details endpoint, edit sets.
- Mobile: history list -> workout details -> exercises and sets; edit sets.
- Checklist: H (history, details, master-details), D
- Done when: finished workout is on top of the history without refresh.
- Verify: manual.

**5.3a Untick a completed set** (0.25 to 0.5 day, added 2026-12-24)
In a workout in progress a completed set can be unticked and ticked again. Unticking marks the set as not completed on the server and keeps its values; it no longer counts for volume, records, previous performance, the forgotten-workout check, the current exercise on the workout bar and the rule that a workout needs a completed set to be finished. Ticking again completes it with a new completion time and starts the rest timer as today; unticking never starts it. History edit is unchanged. The plan must first report how ticking, unticking and finishing with unticked sets work today, and list every place that reads a set's completion time.
- Checklist: C, D, F
- Verify: API tests (untick, tick again, counts in volume, records, previous performance, forgotten flag, finish with only unticked sets refused, other user 404), widget tests, manual check on the emulator.
- Dependencies: 5.3, 5.2b, 9.1, 9.3.

**5.4 Swap exercise in a workout** (1 day, added 2026-12-21, **voluntary extra: not required by the syllabus**)
- Goal: during a workout the client replaces an exercise with another one without losing its place.
- Backend: one atomic call that replaces an exercise of an InProgress workout by another available exercise (catalog or the client's own custom one) and keeps its position; the sets already logged for the replaced exercise go with it, the new exercise starts empty; a duplicate of an exercise already in the workout is refused. When a workout that was started from one of the client's OWN plans (`OwnerClientId` = token user) is finished, the client can choose to update that routine with the swapped exercises (one explicit transaction with the finish; the plan edit goes through the same shared plan mapper as 3.6). Never for a bought plan: a bought plan is the trainer's programming, so the trainer sees what was actually used (7.1) and decides. The finish of a workout without swaps, from a bought plan or from no plan is unchanged.
- Mobile: a "Zamijeni vježbu" action in the exercise menu of the active workout (exercise picker from 5.2, confirmation dialog because logged sets are discarded); at finish, for an own-plan workout with swaps only, a dialog "Ažurirati rutinu?" with the swapped exercises listed and the choices to update or to leave the plan as it is.
- Checklist: D, E (ownership), F, H
- Done when: an exercise is swapped in place during a workout; finishing an own-plan workout offers the routine update and applies it only when accepted; a bought-plan workout never offers it.
- Verify: unit tests for the swap (position kept, duplicate, foreign or deleted exercise, not InProgress) and for the routine update (own plan yes, bought plan never, declined leaves the plan unchanged); manual AVD run.
- Dependencies: 5.2 (and 3.6 for the routine update). If the overrun becomes a problem, 5.4 is dropped together with 3.6 and 4.1a (see section 5).
- Open points for `/plan-step 5.4`: the exact routine-update rule (only exercises swapped at the same position, sets copied from the workout or left as in the plan) and whether it is a flag on the finish call or a separate call.

### Phase 6: Profile, health log, recommender, progress (4.0 days)

**6.1 Profile and health log** (1.5 days: 1 day plus 0.5 day for the goal target, decided 2026-12-21)
- Goal: inputs for the recommender are really entered.
- Backend: profile edit (name, phone, gender, date of birth, HeightCm, photo upload with checks), health log CRUD (one entry per day, paged), current goal (history kept) with an optional target weight (20 to 500 kg) and target date (both or neither; none for "maintain"). The date is 7 days to 2 years ahead; for "lose" the target is below and for "gain" above the latest logged weight (checked only when a weight entry exists). A change of type, target or date adds a history row. Nullable `UserGoals.TargetWeightKg` and `TargetDate` (one migration, existing goals keep null).
- Mobile: profile view and edit with photo and "Izmijeni lozinku", health log list and daily entry form with date picker, goal selector with target weight field and date picker (shown for lose and gain), history with target and date.
- Checklist: H (profile, photo), F, E (upload, ownership), C
- Done when: profile and health entries saved and validated on server and client.
- Verify: manual, endpoint calls with invalid values.

**6.2 Calorie recommender with ML.NET** (2 days)
- Goal: explainable recommendation produced by an ML.NET regression model, exactly as documented. Depends on 1.9.
- Training data: `src/FitTrack.Api/SeedData/Recommender/training-data.csv`, committed, about 5000 rows, generated by a documented script (`scripts/generate-training-data.cs`) with a fixed seed from the energy balance (intake minus weight change x 7700 / 7) together with the body and activity factors (Harris-Benedict), plus noise. Columns: gender, age, height, weight, avg_calories_30d, weight_change_per_week, workouts_per_week; label: maintenance kcal. The dataset is synthetic, and the documentation says so, with the generator formula, value ranges and licence (own work).
- Backend:
  - Missing profile data: if the client's gender, date of birth or height is missing, the API returns a clear "complete your profile" result naming the missing fields (no recommendation row is written, no guessing, no default values). Both phases need these fields.
  - Phase 1 (cold start, under 14 days of data): Harris-Benedict with activity factor from Completed workouts in the last 7 days.
  - Phase 2 (14 or more days of data): the ML.NET regression model (SDCA, a linear trainer) predicts `maintenance` from the user's 30-day features (weekly averages, weight trend from linear regression). The window is exactly 30 dates, today minus 29 through today. Workouts per week are the Completed workouts of the days the window really covers (from the first health-log entry in it to today, at least 14, at most 30), times 7, divided by those days. Deficit or surplus by goal is applied in code on top of the ML.NET maintenance estimate (the model itself is not retrained for it). All signals used: calories, weight, workouts, goal, gender, age, height.
  - **Goal adjustment with a target (goal type Lose or Gain with a target weight and date):** `kgToChange = |current weight - target weight|`, `daysLeft = target date - today`, `dailyAdjustment = kgToChange x 7700 / daysLeft` (kcal per day, a deficit for Lose and a surplus for Gain). The pace is capped at 0.75 kg per week for loss and 0.5 kg per week for gain (`0.75 x 7700 / 7` = 825 and `0.5 x 7700 / 7` = 550 kcal per day at most). The daily calories (maintenance minus deficit, or plus surplus) never go below 1500 kcal for male and 1200 kcal for female; if the floor is reached, the adjustment is reduced to what keeps the floor. The constants (7700, 0.75, 0.5, 1500, 1200) live in one options or constants class.
  - **If the cap or the floor applies**, the explanation says so ("Ciljni datum nije realan ...") and gives a realistic date computed from the recommended calories, after the cap, the floor and the rounding (`kgToChange x 7700 / daily difference` days from today, rounded up), and the recommendation uses the capped value. When the floor leaves no deficit at all, there is no such date: a sentence that stands alone says the target cannot be reached through diet at the smallest safe intake. When a dated target needs a change that rounds to 0 kcal, the explanation says the change is too small to show in daily calories.
  - **Floor above maintenance:** when the maintenance estimate is below the floor, the floor raises the number above maintenance, and no sentence may call it maintenance: the no-goal, maintain, safety, target-reached and default-deficit sentences have separate wording that says so.
  - **Default adjustment by goal type** (lose -500 kcal, gain +300 kcal, maintain 0; defined once) is used, and the explanation says why, when there is no target, or when the target date has passed (or is today, with its own wording) and the target is not reached. When the target is already reached (current weight at or beyond the target), the adjustment is 0 (maintenance) and the explanation suggests changing the goal. Without any goal the result is maintenance and says so. The floors apply to the default adjustments too.
  - **Safety:** no calorie deficit for users under 18, when the current BMI is below 18.5, or when the target weight would mean a BMI below 18.5; maintenance is shown with the reason.
  - **Robustness:** when the features cannot be computed (for example entries in fewer than two weeks), the model cannot run, or its prediction is outside 1200 to 5000 kcal, phase 1 is used and the explanation says so. Calories are rounded to 10. Without any logged weight no number is shown.
  - Explanation: per-prediction feature contributions from ML.NET (`CalculateFeatureContribution` on the linear model). The explanation says that each factor is measured against the average of the training data. A value that rounds to zero is never written with a minus sign. The top factors are rendered in Bosnian (for example "Tvoj prosječni unos od X kcal povećava procjenu za +Y kcal").
  - Model file: trained from the CSV on first start if missing, then saved to the `models` Docker volume and loaded on later starts (no retraining per start). Directory and CSV path come from `.env` (`RECOMMENDER_MODEL_DIR`, `RECOMMENDER_TRAINING_DATA_PATH`), bound to `RecommenderOptions` with `ValidateOnStart`. `PredictionEngine` is not thread-safe: use `PredictionEnginePool` or a lock. The file name carries a hash of the training data, the pipeline and the trainer settings. A file that cannot be loaded is trained again; if saving fails, the model stays in memory and a warning is logged.
  - Regenerated after every health log change and goal change, after that save has committed: a failed recommendation is logged and never blocks or rolls back the save. `GET /recommendations/current` also calculates from the current data (so profile and workout changes count) and stores a row only when the result differs. Comparing and inserting are serialized per user (`sp_getapplock` in a transaction), so parallel requests store one row. Explanation text in Bosnian. Seed 34 days of health logs ending yesterday for the `client` account, only when it has none.
  - The 1.9 startup check is replaced by the real model, which logs whether it was trained or loaded.
- Docs: `recommender-dokumentacija.md` (Bosnian): dataset, features, trainer, evaluation (RMSE and R² on a held-out split), contribution method, model file location, missing-profile behaviour, and the goal adjustment: the formula `kgToChange x 7700 / daysLeft`, the weekly caps (0.75 kg loss, 0.5 kg gain), the calorie floors (1500 male, 1200 female), the realistic date when capped, and when the default adjustment is used and why. It must match the code.
- Mobile: recommendation card with explanation, top factors and phase. The "date is not realistic" sentence (with a later date, or "diet alone") is shown as a separate warning block under the calorie number, in the theme's error container colors, and not inside the explanation paragraph. When profile data is missing the card shows which fields are missing and a button to the profile screen instead of a number.
- Checklist: L
- Done when: unit tests cover both phases with fixed data and the missing-profile result (each of gender, date of birth, height missing). They check that contributions plus bias equal the prediction and that a prediction is reproducible with the committed CSV. Further tests cover the goal adjustment: a reachable target, a target capped at 0.75 kg per week (loss) and 0.5 kg per week (gain) with the realistic date in the explanation, the 1500 and 1200 kcal floors, no target, and a passed target date (default adjustment with the reason), and a reached target (maintenance with the reason). The model file survives `docker compose restart api`. Documentation formulas match the code.
- Verify: `dotnet test`, manual check with seeded client and with a client without a date of birth, `docker compose exec api ls /app/models`.

**6.3 Progress charts** (0.5 day)
- Goal: client sees progress.
- Backend: weight over time, weekly volume per muscle group, personal records per exercise, each one GroupBy query.
- Mobile: charts screen.
- Checklist: D (GroupBy, no N+1), H
- Done when: charts show seeded data.
- Verify: manual, query log shows one query per chart.

### Phase 7: Trainer tools and reviews (1.75 days)

**7.1 Trainer client dashboard and plan editing** (1 day)
- Goal: trainer follows and adjusts clients.
- Backend: trainer's clients (paged, search) with plan progress, last weight trend and unread message count; client's health log (only for the trainer's active clients); edit the personal plan copy.
- Mobile: "Moji klijenti" dashboard, client details, health log view, plan editor reused on the personal copy.
- Checklist: E (ownership), D, H
- Done when: trainer edits a client's plan; the catalog plan is unchanged; client sees the change.
- Verify: manual, ownership test.

**7.1a Replace exercise in the plan editor** (0.25 day, added 2026-12-23)
- Goal: an exercise in a plan is replaced without entering its sets again.
- Backend: the content update accepts a changed exercise on an existing plan row, keeping the row's id (the synchronizer matches by id). Logged workouts keep the exercise that was actually performed, and finished ones keep their link to the plan row. A workout in progress from an own plan that still holds the replaced exercise loses that link, so finishing it does not offer to undo the replacement. Only exercises the user may use are accepted; others give the existing validation or 404 behavior.
- Mobile: the exercise menu in the shared plan editor gets "Zamijeni vježbu". It opens the existing exercise picker and replaces the exercise while keeping the position, the sets and their targets (reps, RIR, unilateral). Replacing with the same exercise does nothing. Works wherever the editor is used (the trainer's own plans, a client's personal plan, a trainer editing a client's copy from 7.1).
- Checklist: D, E, H
- Done when: an exercise is replaced in each of the three uses of the editor and keeps its position, sets and targets; earlier logged workouts are unchanged.
- Verify: tests that the exercise changes and the row id stays, that logs keep their exercise and their link, and that a foreign custom exercise is rejected; widget test for the menu item and the picker flow.
- Dependencies: 7.1.

**7.2 Reviews** (0.5 day)
- Goal: client rates trainer after a Completed plan.
- Backend: create review only for own Completed ClientPlan, one per ClientPlan, average rating feeds catalog sort.
- Mobile: rating dialog from completed plan, ratings on plan and trainer views.
- Checklist: I (review only after Completed, duplicates)
- Done when: review on a Confirmed plan is refused with a clear message.
- Verify: tests, manual.

### Phase 8: Desktop reporting (1.5 days)

**8.1 Admin dashboard** (0.5 day)
- Goal: totals and charts for the admin.
- Backend: one aggregate endpoint (revenue, active plans, trainers, clients, monthly revenue, top 5 trainers by revenue) with GroupBy queries and short `IMemoryCache` caching.
- Desktop: dashboard cards and charts.
- Checklist: D, G
- Verify: numbers match SQL checks.

**8.2 Two PDF reports** (1 day)
- Goal: downloadable and printable reports.
- Backend: report data endpoints with date range and filters (revenue by month and trainer; user activity: workouts, health logs and active plans per user), bounded and aggregated.
- Desktop: report screen with parameters, preview, save as PDF and print (Flutter `pdf` and `printing`).
- Checklist: G (2 PDF reports, search parameter)
- Done when: both PDFs save and print on Windows.
- Verify: manual.

> **MINIMUM VIABLE SUBMISSION (end of Phase 8, about day 23)**
> All sylabus requirements are covered. From here the project can go straight to Phase 10 and be handed in.

### Phase 9: Should-have features (3.5 to 4 days, in priority order)

**9.1 Forgotten-workout adjustment and end time audit** (0.5 day)
- Goal: fix workouts left running.
- Backend: finish accepts end mode (now, custom time, last set time); when the active workout is older than `WORKOUT_FORGOTTEN_THRESHOLD_MINUTES` without activity the API flags it; OriginalEndedAt and EndAdjustedAt stored when EndedAt is adjusted, also from history.
- Mobile: prompt on opening a forgotten workout with the 3 options, default last set time; date-time picker for custom time; edit end time in history.
- Changed at approval: the custom end is chosen as a duration (slider in minutes) instead of a date-time picker; the API still takes `endedAt`.
- Checklist: D (no magic numbers, UtcNow), F
- Verify: unit tests for the three modes and validation; manual with a seeded old InProgress workout.

**9.2 Unilateral sets** (1 day)
- Goal: per-set left/right reps.
- Backend: validation matching the check constraint, volume as sum of sides, records as best side, imbalance hint data.
- Mobile: unilateral switch per set in plan builder, active workout and history edit; new set copies the toggle from the previous set of the same exercise; switch on prefills both sides from Reps; switch off keeps the higher value after a confirmation dialog.
- Note, changed at approval: the plan builder keeps the per-exercise unilateral switch; imbalance hint data = left and right per set only; best set volume in records uses the higher side.
- Checklist: C (constraint), F
- Verify: tests for validation and volume; manual.

**9.3 Previous performance** (1 day)
- Backend: for all exercises in the active workout, one query for the last Completed workout's normal sets. Warm-up sets (`SetType.WarmUp`, exists since 5.3) are ignored when looking for the normal sets; the same query also returns them for the warm-up hints. `WorkoutHistorySeeder` (from 6.3) also seeds a few warm-up sets and a few unilateral sets so they can be seen in the demo (unilateral sets moved here from 9.2 at its approval).
- Mobile: "Prošli put" next to each set.
- Pre-filled hints: when a set row is added for an exercise the client has done before, weight and reps from the matching set of the last session are shown as translucent hint values. Set N gets the previous set N; extra sets get the last previous set; warm-up sets match warm-up sets by `SetType`; bodyweight exercises show no weight; unilateral handling as in 9.2. Marking the set as done accepts the hint and turns it into normal text; typing replaces it. Nothing is pre-filled the first time an exercise is done.
- Weight sanity check: when a set is saved with a weight far above or below the average of the same exercise in the last 3 sessions (threshold as a named constant, about 50%), ask "Jesi li siguran da je ovo ispravna težina?" with "Potvrdi" and "Ispravi". It never blocks, needs at least 2 previous sessions, and skips bodyweight exercises and the first time.
- Note, changed at approval: "Dodaj seriju" keeps copying the previous set of the current workout; hints show on empty rows only.
- Note, changed after review (approved 2026-12-24): no "Prošli put" line under the rows; the translucent hints in the fields are the only display of last time.
- Checklist: D (no N+1)
- Verify: query log shows one query.

**9.4 Personal record detection** (0.5 day)
- Records: the same three definitions as `RecordCalculator` (6.3): heaviest weight, most reps in a single set, best single-set volume (weight x reps). Single side for unilateral (depends on 9.2), normal (non-warm-up) sets only.
- Backend: records are detected when a set is completed (the existing set save request returns the record flags). The first time an exercise is done gives no record. On finish, the records of the workout are recomputed from the completed sets (so a later edit never leaves a stale trophy), and the notification "Novi lični rekord" is sent from the same result.
- Mobile: a trophy appears on the set as soon as the client marks it done, saying which record it is: new heaviest weight, new most reps or new best volume (the same weight with more reps is a volume record). The finish screen lists the records of the workout.
- Note, changed at approval: the finish screen is shown only when there are records; it lists the final best set per exercise and record type; the notification is sent once at finish.
- Checklist: K, D
- Verify: unit tests; manual.

**9.5 Warm-up set marker** (absorbed into 5.3, 6.3 and 9.3; no days of its own)
- Already built: the set type selector ("Zagrijavanje" switch), the "W" row, and the exclusion of warm-up sets from volume (5.3) and records (6.3).
- Moved to 9.3: warm-up sets ignored by previous performance, and seeded warm-up sets.

**9.6 Chart review and polish** (dropped by decision 2026-12-26; the text below is kept for history)
- Goal: review the progress charts from 6.3 (weight line, weekly volume bars) and the dashboard charts from 8.1, and improve them.
- Scope: **scope to be decided after 9.4 with the user.** Nothing below is agreed until then.
- Candidate ideas:
  - weight trend line (moving average) and the goal date on the weight chart;
  - volume comparison across weeks (lines or stacked bars);
  - hover details and empty states on the dashboard charts.
- Checklist: to be set with the scope.
- Dependencies: 6.3, 8.1; scoped after 9.4.

### Review fixes (before Phase 10)

Added 2026-12-26 after the full-project review. Done in order, after Phase 9 and before 10.1, with the usual flow per step. Not included in the estimates in section 5.

| Step | Goal | Status |
|---|---|---|
| R.1 | Quick wins from the full-project review | todo |
| R.2 | Payment honesty and refunds | todo |
| R.3 | Plan integrity | todo |
| R.4 | Gaps against the promises | todo |

**R.1 Quick wins from the full-project review**
- Lists without a limit: `/muscle-groups/all`, `/equipment-types/all`, `/split-types/all` (the sylabus calls unbounded lists a reason for rejection). Add a maximum page size or a hard cap and keep the apps working.
- Admin changes their own password without the old password: require the old password for one's own password; only editing other users is exempt.
- Notification when a plan is completed (the sylabus requires notifications for status changes).
- Desktop lists hide load errors: show the error and a retry instead of an empty list.
- Mobile: pressing Back during "Odbaci" removes the home screen (black screen); the goal date picker fails to open for a near date.
- Minor findings from the review report may be added here at approval.

**R.2 Payment honesty and refunds**
- Failed or pending refunds are recorded as such; the client is told the money was returned only when the refund really succeeded.
- A charged client must not keep seeing "Nije plaćeno" and "Kupi plan" after a dropped connection: reconcile with the real Stripe payment status when the purchase is opened, and poll after payment instead of relying on one response.
- A refund is allowed only before the plan's first day; from the first day on the client cannot cancel with a refund (enforced on the server, not only in the app). This narrows the full-refund rule of 2026-12-20.
- Cancelling a seeded demo purchase (fake `seed_` payment id) says honestly "demo data, no real payment, nothing to refund" and never claims a refund. It still cancels the purchase.

**R.3 Plan integrity**
- Once a purchase of a plan exists, its duration and price are locked (server-side). Workouts, exercises, sets and reps stay editable by the trainer. For different terms the trainer makes a new plan.
- An abandoned unpaid purchase must not block deleting the plan, and the trainer must be able to see it, or it must expire or be ignored.
- The client can read the plan they paid for (read-only list of workouts, exercises, sets and reps), and the wrong text saying that details appear after the trainer confirms is fixed.

**R.4 Gaps against the promises**
- User photos shown next to names where the sylabus requires it.
- The admin screen for trainers' plans promised in `docs/FitTrack-projekat-sazetak.md`: the implementation plan proposes the smallest sensible read-only version.

**Decisions (2026-12-26)**
- Payments use Stripe only; PayPal (P.1) is dropped.
- Roles and statuses stay fixed values in code, with no admin forms for them. To be mentioned to the professor.
- 9.6 chart polish and the muscle-heatmap idea are dropped.

### Phase 10: Sylabus review and release (5 to 7 days)

**10.1 Full checklist pass** (2 days): run `/review-step` style review over the whole repository for every section A to M; fix every fail; remove dead code, unused imports, leftover TODOs in code.
**10.2 Documentation and seed review** (0.5 day): README accurate (commands, credentials, Stripe test card, feature list), `recommender-dokumentacija.md` matches code, seed covers every screen.
**10.3 Clean-machine test** (1 day): fresh clone into a new folder, `.env` from the ZIP, `docker compose up -d --build` with empty volumes; Windows release EXE against `localhost`; APK dragged into a wiped AVD against `10.0.2.2`; walk every role's main flows; fix and repeat.
**10.4 Release** (0.5 to 1 day):
- `flutter clean` + release builds, `fit-build-20gg-mm-dd.zip` (APK + Windows `Release` folder).
- Regenerate `.env-tajne.zip` from the final `.env` (docs/SETUP.md section 4), commit it, verify it is tracked with `git ls-files | grep env-tajne`, and test extracting it in a fresh clean clone before the release.
- Check immutability is on, draft release with tag `predaja-20gg-mm-dd`, upload and verify the ZIP, publish; DL gets the exact `releases/tag/...` link and the ZIP password.
- Updated prijava document attached with the delivery. It must describe exactly what was implemented, including News, Notifications, the workout timer and every should-have feature that was built; it must remove every cut feature; mobile prototypes at most 14 cm high; mockups added for new screens that were built (for example the unilateral toggle); the PayPal note answered.
**Buffer** (1 to 2 days).

## 4. Dependencies and parallel work

| Step | Depends on | Can run in parallel with |
|---|---|---|
| 1.1 | 0.1 | none |
| 1.2 | 1.1 | 1.7 (shared package parts that do not call the API) |
| 1.3 | 1.1 | 1.2 |
| 1.4 | 1.2, 1.3 | 1.7 |
| 1.5 | 1.4 | 1.7 |
| 1.6 | 1.4 | 1.7, 1.8 |
| 1.7 | 1.1 | 1.2 to 1.6 |
| 1.8 | 1.6, 1.7 | 2.1 API part |
| 1.9 | 1.8 | 2.1 |
| 2.1 | 1.5, 1.7 | 1.8 |
| 2.2 | 2.1 | 3.1 |
| 2.3 | 1.6, 1.7 | 3.1 |
| 3.1 | 2.2 | 2.3 |
| 3.2a | 3.1 | 2.3 |
| 3.2 | 3.2a, 1.8 | 3.3, 2.3 desktop part |
| 3.3 | 3.1, 1.8 | 3.2 |
| 3.4 | 3.3 | 4.3 |
| 3.5 | 3.4, 1.6 | 4.3 |
| 3.6 | 3.2, 3.5 | 4.1, 4.3 |
| 4.1 | 3.5, 2.3 | 4.3 |
| 4.1a | 4.1, 3.5, 2.3 | 4.3 |
| 4.2 | 4.1a | 5.1 |
| 4.3 | 2.1 | 3.4 to 4.2 |
| 5.1 | 3.5, 3.6, 2.2 | 4.2, 8.1 |
| 5.2 | 5.1 | 6.1 API part, 8.1 |
| 5.2a | 5.2 | 6.x, 7.x, 8.x |
| 5.2b | 5.2, 9.1 | 6.x, 7.x, 8.x |
| 5.3 | 5.2 | 6.1 |
| 5.3a | 5.3, 5.2b, 9.1, 9.3 | 6.x, 7.x, 8.x |
| 5.4 | 5.2, 3.6 | 6.1 |
| 6.1 | 1.8 | 5.x |
| 6.2 | 6.1, 5.1, 1.9 | 7.2, 8.x |
| 6.3 | 5.3 | 7.1, 8.x |
| 7.1 | 3.5, 4.2, 6.1 | 8.x |
| 7.1a | 7.1 | 7.2, 8.x |
| 7.2 | 3.5 | 6.x, 8.x |
| 8.1 | 3.5 | any mobile step |
| 8.2 | 8.1, 5.3, 6.1 | any mobile step |
| 9.1 to 9.4 | 5.3 and their numbered predecessor | 9.3 can run with 9.2 |
| 9.6 | 6.3, 8.1, scoped after 9.4 | none |

Parallel lanes in practice:
- Recommended: one Claude Code session at a time. The "parallel with" column shows what does not block what; it is not an instruction to run sessions side by side.
- A second session is allowed only when one session works only in `apps/fittrack_desktop` and the other only in `apps/fittrack_mobile`, never on the same files (including `apps/fittrack_shared`, `src/` and `docs/PROGRESS.md`) and never in the same git working tree.
- If two sessions are used, give each its own git worktree (`git worktree add ../fittrack-mobile step-N`) or branch, and merge one step at a time so each step still gets its own commit and review.
- Still finish each feature end to end (API, then screen) before starting the next feature.

## 5. Time estimate and cut line

| Phase | Days | Running total |
|---|---|---|
| 0 Setup | 0.5 | 0.5 |
| 1 Foundation | 5.75 | 6.25 |
| 2 Admin core | 2.5 | 8.75 |
| 3 Plans, purchase and own plans (incl. 3.6, 1.25) | 6.25 | 15.0 |
| 4 Notifications, chat, news (incl. 4.1a, 0.5) | 3.0 | 18.0 |
| 5 Workout logging (incl. 5.2a, 0.25, 5.2b, 0.5, 5.3a, 0.25 to 0.5, and 5.4, 1.0) | 4.5 to 4.75 | 22.5 to 22.75 |
| 6 Profile, health, recommender, charts (incl. the goal target in 6.1, 0.5) | 4.0 | 26.5 to 26.75 |
| 7 Trainer tools, reviews (incl. 7.1a, 0.25) | 1.75 | 28.25 to 28.5 |
| 8 Desktop reporting | 1.5 | **29.75 to 30.0 (MVS)** |
| 9 Should-haves (incl. 9.6, 0.5 to 1.0) | 3.5 to 4.0 | 33.25 to 34.0 |
| 10 Review and release | 5.0 to 7.0 | 38.25 to 41.0 |

**The full plan does not fit in 28 days, and since the ML.NET decision (2026-12-19) not even the MVS does.** Phases 0 to 8 plus the minimum 5 release days now come to 34.75 to 35.0 days, which is **6.75 to 7.0 days over the 28-day limit** (before: exactly 28). The overrun comes from step 1.9 (+0.25 day), the ML.NET recommender in 6.2 (+1 day), the plan builder redesign in 3.2 and 3.2a (+1 day, decided 2026-12-20: rep ranges, tabs and compact set rows) the client's own plans in step 3.6 (+1.25 days, decided 2026-12-20) the notification links in step 4.1a (+0.5 day, decided 2026-12-20) the exercise swap in step 5.4 (+1 day, decided 2026-12-21) the goal target weight and date in step 6.1 (+0.5 day, decided 2026-12-21) and the exercise replacement in the plan editor in step 7.1a (+0.25 day, added 2026-12-23), the optional rest timer in step 5.2a (+0.25 day, added 2026-12-23), the active workout bar in step 5.2b (+0.5 day, added 2026-12-24) and unticking a completed set in step 5.3a (+0.25 to 0.5 day, added 2026-12-24). The should-have days do not fit at all.
> **Overrun: 6.75 to 7.0 days.** It must be absorbed by time saved in Phases 1 to 8 (steps that finish ahead of estimate), by the 1 to 2 day buffer, or by shortening Phase 10 to its 5-day minimum. If the overrun is still open after Phase 5, tell the professor or move the submission date before cutting any must-have.
> **Step 3.6 is a voluntary extra.** The syllabus does not require client-made plans. It was moved into Phase 3 (before 5.1) so that the workout start rule and the plan list in 5.1 and 5.2 are written once; its cost is 1.25 days because the start-from-own-plan work (about 0.25 day) is already counted inside 5.1 and 5.2. If the overrun becomes a problem, **3.6 is the first thing dropped from Phases 1 to 8**: 5.1 then starts only from empty or from a Confirmed ClientPlan, "Moji planovi" has no "Vlastiti" tab, and the overrun goes back to 5.5 to 5.75 days. Step 4.1a is not required by the syllabus either: without it the overrun is 0.5 day smaller, and 4.2 would open the chat from a notification without a shared link logic. **Step 5.4 is a voluntary extra too** (1 day): it is dropped together with 3.6 and 4.1a, 5.2 stays as built, and the overrun is 1 day smaller; without 3.6, 4.1a and 5.4 together it is 4.0 to 4.25 days. Everything else in Phases 1 to 8 stays; the whole should-have block (Phase 9) is already beyond the cut line. If 3.6 is dropped after it was built, remove its migration columns in Phase 10 so no field lacks a function.

> **CUT LINE (strict 28 days): between Phase 8 and Phase 9.**
> Cut from the bottom, in this order: 9.6 chart polish, 9.4 PR detection, 9.3 previous performance, 9.2 unilateral sets, 9.1 forgotten-workout adjustment.
> Time saved before Phase 9 moves the line down step by step: 9.1 first (0.5 day), then 9.2 (1 day), 9.3 (1 day), 9.4 (0.5 day) and 9.6 (0.5 to 1 day). The database already contains all should-have columns, so cutting a step only leaves unused defaults: when a step is cut, remove its unused columns in Phase 10 so no table field lacks a function.
> Never cut anything in Phases 1 to 8 or Phase 10.

Dropped on 2026-12-26 (Stripe only). Originally: optional PayPal step (P.1, 1 day: `PayPalPaymentService` with Orders API sandbox, deep-link return, refund) is placed after 9.4 if the professor says Stripe is enough. If he requires PayPal, P.1 moves directly after 3.5 and pushes the cut line up by one day (cut 9.1 too).

### Candidate additions (not planned, not in the totals)

These are ideas only. They are not steps, they add no days to the table in section 5, and the cut line does not move.

- **PR badges** are part of 9.4 (a trophy on a set and on the finish screen, for a weight, reps or volume record). Nothing extra to plan.
- **XP and levels** (about 1 to 1.5 days). Only after everything else planned is done and only if time remains. XP stored per user and awarded inside the workout-finish transaction, a level formula, and a card on the profile or home screen. Depends on 9.4.
- **Trainer view of a client's progress and history** (optional, only after Phase 8). Read-only, for clients with a Confirmed plan of the trainer, reusing the 6.3 progress endpoints and the workout history. Left out of 7.1 on 2026-12-23.
- **Notify the client when the trainer edits their plan** (optional). A notification from the plan-content save of 7.1, opened like the other plan notifications. Left out of 7.1 on 2026-12-23.


## 6. Open questions and risks to settle before step 1.1

1. **PayPal**: ask the professor whether Stripe alone satisfies his note. Decided 2026-12-26: Stripe only, PayPal (P.1) dropped.
2. **ML.NET**: resolved 2026-12-19, the professor confirmed the recommender must use ML.NET. Phase 2 is an ML.NET regression (+1 day in 6.2), and step 1.9 checks the runtime first. Risk: Microsoft.ML native libraries may not run on Alpine, so the Api image may move to Debian slim (decided in 1.9).
3. **Submission date**: the exact deadline of the exam term decides whether day 28 is real; confirm it.
4. **ClientPlan flow (proposed default)**: purchase creates Pending + payment; trainer accepts (Confirmed) or rejects with reason (Cancelled + full refund); client or admin may cancel Pending or Confirmed with reason and a full refund of the charged amount; Completed only after EndDate. Confirm or change the refund rule for Confirmed plans.
5. **Roles and statuses**: Roles is a seeded read-only table and statuses are C# enums (needed by the state machines). The sylabus asks for CRUD of "statuses" as reference data; confirm this reading with the professor if unsure. Decided 2026-12-26: they stay fixed values in code with no admin forms; mention it to the professor.
6. **Stripe on the reviewer's machine**: webhooks need Stripe CLI, which the reviewer will not run. Server-side verification (`POST /payments/{id}/verify`) is the primary confirmation path; the webhook is an extra path. Both idempotent.
7. **Currency**: `.env.example` uses `bam`; check it in the Stripe test dashboard on day 1, otherwise use `eur`.
8. **Trainer verification input**: the summary does not mention a certificate upload. Default: trainer bio only, admin decides. Confirm.
9. **SQL Server container** needs about 2 GB RAM in Docker Desktop (WSL 2). Check Docker resources before 1.1.
10. **Seed images and fonts** must be free to redistribute (own photos or CC0); fonts are bundled so the clean-machine test works offline.
11. **Holidays**: the 28-day window crosses New Year; plan the calendar so Phase 10 does not fall on days you cannot work.
