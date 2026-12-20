# FitTrack: Progress

Claude updates this file at the end of every step, in the same commit as the step.
Status: `todo`, `in progress`, `done`, `cut`. A step is `done` only after build, tests, verification and the `/review-step` checklist report all pass.

| Step | Goal | Checklist | Status | Commit | Notes |
|---|---|---|---|---|---|
| 0.1 | Repository and machine setup | B, M | done | c72b323 | Manual setup done 2026-12-15 |
| 1.1 | Solution skeleton and Docker Compose | A, B, D | done | 623291f | Commit "Step 1.1: Solution skeleton and Docker Compose". SDK pinned in global.json. Alpine images (invariant globalization: use explicit date formats in emails). SQL Server published on host port 14333, RabbitMQ management on 15672. Worker healthcheck uses a heartbeat file |
| 1.2 | Full data model and initial migration | C, D | done | a5a5602 | Commit "Step 1.2: Full data model and initial migration". 25 tables, migrations applied on startup with retry. The API image installs ICU and turns invariant globalization off, because SqlClient does not run in invariant mode on Alpine (the Worker stays invariant). Extra integrity rules approved in the plan: Reviews rating check, one current UserGoal, one Pending TrainerVerification per trainer. Roles are empty until step 1.5 |
| 1.3 | API cross-cutting base | D | done | ec0183b | The generic reference-data service base moved to step 2.1 (no consumer before it). Swashbuckle 10.3.1 (supports .NET 10). No stack traces or internals are ever returned, in any environment. Paging cap is proven by tests (no list endpoint yet) |
| 1.4 | Authentication and authorization | E, F, D | done | 5f43be4 | Commit "Step 1.4: Authentication and authorization". PBKDF2 with a new PasswordSalt column (migration AddPasswordSalt). Roles are seeded from this step, 1.5 extends the seeder. Verified-trainer guard moved to 3.1. Microsoft.Bcl.Cryptography pinned to 10.0.16 because JwtBearer brought in a vulnerable version |
| 1.5 | Base seed | C, E | done | d0da77d | Commit "Step 1.5: Base seed". 67 exercises and 11 demo accounts (password `test`); `client4` is seeded deactivated. Catalog is seeded only into an empty database, accounts when missing. Placeholder PNGs in SeedData/Images are re-copied to uploads when changed, so uploads in 2.2 and 6.1 must use other file names. Demo e-mails are `@example.com`, so test password reset (1.6) with a registered real address |
| 1.6 | Worker, RabbitMQ and password reset | A, E, B | done | 18f33ad | Commit "Step 1.6: Worker, RabbitMQ and password reset". Reset limits: 5 wrong tries, 1 request per minute, 10 codes per 24 h. The Worker exits when it stops consuming (also on a broker restart) and Docker restarts it. `[AllowAnonymous]` on the two reset endpoints is accepted |
| 1.7 | Flutter shared package and desktop shell | B, F, H, G | done | 40a8a37 | Commit "Step 1.7: Flutter shared package and desktop shell". Uses `material_ui` because `flutter/material.dart` is deprecated in Flutter 3.50; built-in widget texts are Bosnian (`AppLocalization`). Fonts are the official Google Fonts files (Inter only as a variable font). The Windows build needs Developer Mode. Secure storage failures surface as `TokenStorageException`, because the Windows plugin does not throw `PlatformException`. 1.8 reuses `SessionController`, `ApiClient` and the theme |
| 1.8 | Mobile shell and account screens | H, F, B | done | db9ef5a | Commit "Step 1.8: Mobile shell and account screens". Application id `ba.fittrack.mobile`. The Android build needs NDK 28.2.13676358 and CMake 3.22.1. No network security config: Dart's HTTP client does not read it, so plain HTTP to the local API works without one. Manual checks were run by Benjamin on 2026-12-16, after the step commit db9ef5a (the step was marked done before them), and all passed: password reset on the emulator with a real e-mail and the 6-box input (wrong code error, pasted right code, login with the new password, resend countdown); desktop wrong password, login with spaces around the username, logout. Known small issues, not fixed: (a) X on the new-password screen also discards the typed e-mail of the forgot-password screen without asking; (b) Back and X stay enabled while "Pošalji novi kod" is in flight, and resend and submit can run at the same time; (c) "Zaboravili ste lozinku?" and "Registrujte se" stay enabled while a login is in progress; (d) switching tabs during logout re-enables "Odjava" |
| 1.9 | ML.NET runtime check | A, B, D | done | c7f86d2 | Commit "Step 1.9: ML.NET runtime check". Microsoft.ML 6.0.0. Decision: the Api image stays on Alpine, because the check passed in the running Alpine 3.24 container (`docker compose logs api`: "ML.NET runtime check passed: predicted value 23.0078, reloaded model value 23.0078, 3 feature contributions", 0 restarts, all 4 containers healthy). Caveat: the package ships only `libLdaNative.so` for linux-x64 and SDCA is managed code, so this proves SDCA, save, load and feature contributions only. If 6.2 uses a trainer with native code (LightGBM, FastTree, LDA), re-check it on Alpine. The check runs in a `BackgroundService` and never blocks or stops startup; the xUnit tests (`MlRuntimeCheckTests`) are the guard |
| 2.1 | Reference data CRUD | C, D, F, G | done | bedad5d | Commit "Step 2.1: Reference data CRUD". Generic `ReferenceDataService<TEntity>` over `IReferenceData`, three thin services and one abstract controller with three routes (`/muscle-groups`, `/equipment-types`, `/split-types`). Paged search queries the database, newest first; `GET .../all` is unpaged and cached in `IMemoryCache` (10 min), every write drops the cache. `UsageCount` is in the list response and counts soft-deleted rows too, because their foreign keys still exist. Names are unique ignoring letter case, trimmed on binding; saving an item with its own name is allowed. A foreign-key failure on delete (race with the usage check) returns the same 409 message. `CatalogSeeder` seeds only when split types, muscle groups, equipment types and exercises are all empty; exercises are never hard-deleted, so admin edits cannot cause re-seeding at the next start. Split-type usage message is covered by xUnit only, no plans are seeded. Desktop manual check run by Benjamin: passed |
| 2.2 | Exercises with images | C, D, E, F, G | done | 75652c4 | Commit "Step 2.2: Exercises with images". Migration AddExerciseNameIndex: filtered unique index on Exercises.Name where IsCustom = 0 and IsDeleted = 0 (step 1.2 had none), so a deleted catalog exercise frees its name; the code check is case-insensitive and trimmed, custom exercises have no uniqueness rule. Only Admin creates (POST /exercises); edit, delete and image keep the owner rule (custom: creator, catalog: Admin) and are tested through rows inserted in the database, trainer and client creation comes in 3.1 and 5.x. Images: png, jpeg, webp by MIME and magic bytes, stored as GUID names, old uploaded file removed on replace (seed files are never deleted), download checks visibility, stays inside the uploads folder and sends the detected type with nosniff. Upload limit is UploadOptions.MaxSizeBytes, enforced early by UploadSizeLimitFilter; the middleware maps server-refused requests (413) without logging an error. Image URLs carry the file name as ?v= so cached bytes never go stale. A failed save after an image upload deletes the new file again (tested). The plan-usage delete block (non-deleted plans containing the exercise) is only tested with rows inserted in the database: **it needs a live check in 3.1** once plans can be created. Muscle group and equipment usage counts still include soft-deleted exercises (their foreign keys exist), so the filtered exercise list can show fewer rows than the count. file_picker pinned to 13.6.3 (no advisories on pub.dev, Windows debug build succeeds); http_parser is now a direct dependency of fittrack_shared for multipart uploads |
| 2.3 | Trainer verification and user management | I, F, G, E | done | d6a4e40 | Commit "Step 2.3: Trainer verification and user management". All timestamps leave the API as UTC with a trailing Z: a value converter in FitTrackDbContext (ConfigureConventions) marks every DateTime read as Kind Utc, tested on the users and verifications lists; the Dart `parseServerTime` stays as a safety net and is the only timestamp parser in the Dart code. Manual checks passed (real inbox, desktop). Known limitation: a rejected trainer stays rejected, there is no re-application (Rejected is final in the state machine). Deactivating or changing the password of a user calls `ITokenStateService.Update`, so the old token stops working at once |
| 3.1 | Plans API | D, E, C, F | todo | | Deactivating a trainer (2.3) does not look at the trainer's plans yet: decide here what happens to published plans and active ClientPlans of a deactivated trainer |
| 3.2 | Mobile trainer plan builder | F, H | todo | | |
| 3.3 | Mobile plan catalog and details | H, F | todo | | |
| 3.4 | Payments with Stripe behind IPaymentService | J, I, E | todo | | Check the BAM currency in the Stripe test dashboard first, otherwise use EUR |
| 3.5 | ClientPlan state machine, cancel and refund | I, J, F, G | todo | | Deactivating a client (2.3) does not look at the client's ClientPlans yet: a rule is needed for a deactivated client with an active or paid plan |
| 4.1 | Notifications with SignalR | K, C, E | todo | | |
| 4.2 | Chat | E, K, D | todo | | |
| 4.3 | News | K, G, F | todo | | |
| 5.1 | Workouts API | D, E, F, I | todo | | |
| 5.2 | Mobile active workout | F, H | todo | | |
| 5.3 | Workout history (master-details) | H, D | todo | | |
| 6.1 | Profile and health log | H, F, E, C | todo | | |
| 6.2 | Calorie recommender with ML.NET | L | todo | | 2 days, depends on 1.9. Regression model, per-prediction feature contributions, documented synthetic training dataset, model file in the `models` volume via `.env`. Missing gender, date of birth or height returns a "complete your profile" result, no guessing |
| 6.3 | Progress charts | D, H | todo | | |
| 7.1 | Trainer client dashboard and plan editing | E, D, H | todo | | |
| 7.2 | Reviews | I | todo | | |
| 8.1 | Admin dashboard | D, G | todo | | |
| 8.2 | Two PDF reports | G | todo | | |
| **MVS** | **All sylabus requirements covered** | A-M | | | |
| --- | **CUT LINE (strict 28 days)** | | | | |
| 9.1 | Forgotten-workout adjustment and end time audit | D, F | todo | | |
| 9.2 | Unilateral sets | C, F | todo | | |
| 9.3 | Previous performance | D | todo | | |
| 9.4 | Personal record detection | K, D | todo | | |
| 9.5 | Warm-up set marker | D, F | todo | | |
| P.1 | PayPal (optional, only if needed) | J | todo | | Depends on professor's answer |
| 10.1 | Full checklist pass | A-M | todo | | The mobile launcher icon is still the default Flutter logo (check the desktop icon too); replace it in Phase 10 |
| 10.2 | Documentation and seed review | C, M | todo | | README must tell the reader to register with a real e-mail to try password reset, because seeded accounts use `@example.com` |
| 10.3 | Clean-machine test (AVD and Windows) | M | todo | | |
| 10.4 | Release (build ZIP, .env ZIP, immutable draft release, prijava) | M | todo | | |

## Open questions

| Plan item | Question | Answer | Date |
|---|---|---|---|
| 1 | Is Stripe alone enough, or is PayPal required? | | |
| 2 | Is ML.NET required for the recommender? | Yes, required (professor confirmed). Plan overrun of 1.25 days is recorded in MASTER_PLAN section 5 | 2026-12-19 |
| 3 | Exact submission deadline | | |
| 4 | Refund rule for cancelling a Confirmed plan | | |
| 5 | Roles read-only, statuses as enums: acceptable? | | |
| 8 | Trainer verification: bio only, no certificate upload? | | |
| 1, 2, 3, 5 | Ask the professor in one email: PayPal required? ML.NET required? Roles and statuses as seeded table/enums without admin CRUD forms OK? Exact submission date? | | |
