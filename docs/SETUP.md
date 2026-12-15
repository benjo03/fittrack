# FitTrack: Machine, accounts and Git setup (Phase 0)

Everything in this file is done by hand, once, before step 1.1.

## 1. Tools to install

Use the newest stable release of each tool on the day you install it, and write the exact versions into the table at the bottom so the release notes can name them.

| Tool | Version | Check command | Expected |
|---|---|---|---|
| .NET SDK | 10.0.x (LTS) | `dotnet --list-sdks` | a `10.0.` line |
| EF Core CLI | 10.0.x | `dotnet tool install --global dotnet-ef` then `dotnet ef --version` | `10.0.` |
| Flutter SDK | latest stable (3.4x) | `flutter --version` and `flutter doctor -v` | channel stable, no errors for Windows and Android |
| Visual Studio 2026 "Desktop development with C++" workload | needed by Flutter Windows builds | `flutter doctor` | "Visual Studio - develop Windows apps" checked |
| Android Studio + SDK + emulator | latest stable, one AVD with a recent Google APIs image | `flutter emulators` and `adb devices` | AVD listed, device listed when running |
| Docker Desktop (WSL 2 backend) | latest stable, Compose v2 | `docker --version`, `docker compose version`, `docker run --rm hello-world` | versions printed, hello-world runs |
| Docker resources | at least 4 GB RAM for Docker (SQL Server needs about 2 GB) | Docker Desktop -> Settings -> Resources | |
| Git | latest | `git --version` | |
| GitHub CLI | latest | `gh --version`, `gh auth status` | logged in to your account |
| Stripe CLI (optional, webhook testing only) | latest | `stripe --version` | |
| 7-Zip (for the encrypted .env ZIP) | latest | `7z` | |

Quick readiness check (PowerShell):

```powershell
dotnet --list-sdks; dotnet ef --version; flutter --version; flutter doctor; flutter emulators;
docker --version; docker compose version; git --version; gh --version; gh auth status
```

Pinned Docker images are chosen and verified in step 1.1 (exact tags from Docker Hub and MCR, never `latest`):
SQL Server 2022 (`mcr.microsoft.com/mssql/server:2022-CU<nn>-ubuntu-22.04`), RabbitMQ 4.x with management plugin (`rabbitmq:4.<x>-management`), .NET 10 SDK and ASP.NET runtime images (`mcr.microsoft.com/dotnet/sdk:10.0`, `mcr.microsoft.com/dotnet/aspnet:10.0`, `mcr.microsoft.com/dotnet/runtime:10.0`).

## 2. Accounts and keys

Copy `.env.example` to `.env` in the repository root, then fill in:

| What | Where to get it | `.env` variables |
|---|---|---|
| Stripe test mode keys | dashboard.stripe.com -> switch to Test mode -> Developers -> API keys | `STRIPE_SECRET_KEY` (sk_test_...), `STRIPE_PUBLISHABLE_KEY` (pk_test_...) |
| Stripe webhook secret (optional) | `stripe listen --forward-to localhost:5000/api/payments/stripe/webhook` prints it | `STRIPE_WEBHOOK_SECRET` (whsec_...) |
| Stripe currency check | Stripe test dashboard: create a test payment in BAM; if refused use EUR | `PAYMENT_CURRENCY` |
| SMTP account that sends real email | e.g. a dedicated Gmail account with 2-step verification and an App Password (smtp.gmail.com, 587, SSL/STARTTLS), or a free tier of a transactional provider | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USE_SSL`, `SMTP_USERNAME`, `SMTP_PASSWORD`, `SMTP_FROM_ADDRESS`, `SMTP_FROM_NAME` |
| PayPal sandbox (optional) | developer.paypal.com -> Apps & Credentials -> Sandbox -> create app | `PAYPAL_CLIENT_ID`, `PAYPAL_CLIENT_SECRET` |
| SQL Server SA password | choose: 8+ chars, upper, lower, digit, symbol | `SA_PASSWORD` |
| JWT key | generate: `[Convert]::ToBase64String((1..64 | % {Get-Random -Max 256}))` in PowerShell or `openssl rand -base64 64` | `JWT_KEY` |
| RabbitMQ user | choose a username and password | `RABBITMQ_USERNAME`, `RABBITMQ_PASSWORD` |
| GitHub account | github.com, logged in with `gh auth login` | none |

Do not reuse a personal password anywhere. The `.env` is later shipped only inside the password-protected `.env-tajne.zip`.

## 3. Git and GitHub setup

Run from the folder that will become the repository root (the content of `fittrack-repo/`).

```bash
git init -b main
git check-ignore -v .env          # must print the .gitignore rule; if it prints nothing, stop
git check-ignore .env-tajne.zip   # must print nothing (see the note below)
git add .
git status                        # confirm .env is NOT listed
git commit -m "Step 0.1: Planning and setup files"
gh repo create fittrack --public --source=. --remote=origin --push
```

Note on the ignore checks: `git check-ignore -v .env` must print the `.env` rule. For `.env-tajne.zip` use the command without `-v`, which must print nothing: with `-v`, git also prints the matching negation rule (`.gitignore:17:!.env-tajne.zip`), which means the file is **not** ignored. Build ZIPs such as `fit-build-20gg-mm-dd.zip` stay ignored.

Enable release immutability **before any release is ever created** (it only applies to releases published after it is turned on):

1. Open the repository on GitHub -> **Settings**.
2. In the **General** page, find the **Releases** section.
3. Check **Enable release immutability** and save.
4. Confirm: the checkbox stays checked after reloading the page.

Rules from now on:
- Never create a release or tag `predaja-*` before step 10.4.
- Every release starts as a draft; publish only after the ZIP upload is verified.
- After the submission deadline, push nothing to the repository.

## 4. Encrypted .env ZIP

The sylabus (9.2) replaces `.env` with a password-protected `.env-tajne.zip` in the same folder, the repository root. It is committed to git (the `.gitignore` has `!.env-tajne.zip`), and the password is given only on the DL system.

Create it in the repository root with 7-Zip, AES-256:

```powershell
7z a -tzip -mem=AES256 -p .env-tajne.zip .env
```

`-p` with no value makes 7-Zip prompt for the password twice, so the password never appears in the command or the shell history.

File names: the ZIP format cannot encrypt file names (7-Zip's `-mhe=on` works only for the `.7z` format, which the sylabus does not ask for). Anyone can see that the archive holds a file named `.env`; the content is AES-256 encrypted. That is acceptable because the name reveals nothing secret.

Password and secret hygiene:
- The repository is public, so anyone can download the ZIP and try to crack it offline, with no limit on attempts. Use a long random password (at least 20 characters, generated by a password manager) and keep it in the password manager. Never use the sylabus example password `fit` or any password you use elsewhere.
- Put only throwaway values inside: a dedicated SMTP account created for this project, Stripe test keys (`sk_test_`, `pk_test_`) and PayPal sandbox credentials only, never live keys.
- After grading, rotate everything that was in the ZIP: delete or change the SMTP app password, roll the Stripe test keys, reset PayPal sandbox credentials.

Keep it in sync:
- Whenever `.env` changes, delete the old `.env-tajne.zip`, create it again with the command above, and commit it.
- Check that it is tracked: `git ls-files | grep env-tajne` prints `.env-tajne.zip`.
- Check that a clean clone can extract it: clone the repository into a new folder, run `7z x .env-tajne.zip`, enter the password, and confirm `.env` appears next to `docker-compose.yml` and `docker compose up -d --build` starts.

## 5. Installed versions

| Tool | Version |
|---|---|
| .NET SDK | 10.0.405 (11.0.101 also installed; repo pinned to 10 by global.json) |
| dotnet-ef | 10.0.16 |
| Flutter | 3.50.3 |
| Dart | 3.14.3 |
| Docker Desktop | 4.102.0 (Docker 29.10.1, Compose v5.8.1) |
| Android emulator image | Pixel 9, API 35, Google APIs x86_64 |
| Git | 2.45.1 |
| gh | 2.106.1 |
