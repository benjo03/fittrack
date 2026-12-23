# FitTrack

Seminarski rad iz predmeta Razvoj softvera II, FIT. Autor: Benjamin Muratović, IB220324.

FitTrack spaja logiranje treninga, praćenje težine i kalorija s objašnjivom preporukom kalorija i vezu klijenta s personalnim trenerom. Trener kreira i prodaje planove treninga, klijent ih kupuje, logira treninge i prati napredak.

- **Desktop (Windows, Flutter):** administracija (vježbe, referentni podaci, verifikacija trenera, korisnici, planovi, obavijesti, izvještaji).
- **Mobilna (Android, Flutter):** trener i klijent.
- **Backend:** ASP.NET Core Web API, SQL Server (baza `220324`), RabbitMQ, zaseban Worker servis za slanje e-mailova, Docker Compose.

## Struktura repozitorija

| Putanja | Sadržaj |
|---|---|
| `src/FitTrack.Api` | REST API, SignalR, EF Core |
| `src/FitTrack.Worker` | Worker servis (RabbitMQ consumer, slanje e-mailova) |
| `src/FitTrack.Contracts` | Zajedničke poruke za RabbitMQ |
| `tests/FitTrack.Api.Tests` | Testovi poslovne logike |
| `apps/fittrack_desktop` | Flutter desktop aplikacija (admin) |
| `apps/fittrack_mobile` | Flutter mobilna aplikacija (trener, klijent) |
| `apps/fittrack_shared` | Zajednički Flutter kod (API klijent, modeli, autentifikacija) |
| `docs/` | Plan, napredak i pravila predmeta |
| `recommender-dokumentacija.md` | Opis sistema preporuke |
| `scripts/` | Generator sintetičkog skupa podataka za preporuku |

## Preduslovi

- Docker Desktop
- Flutter SDK (stabilna verzija) s podrškom za Windows desktop i Android
- Za Windows build: Visual Studio s workloadom "Desktop development with C++" i uključen Windows Developer Mode (Settings > System > For developers)
- Android emulator (AVD)

## Pokretanje backenda

Fajl `.env-tajne.zip` nalazi se u korijenskom folderu repozitorija, a šifra za njega navedena je na DL sistemu.

1. Raspakovati `.env-tajne.zip` u korijenski folder repozitorija (šifra je navedena na DL-u). Rezultat je fajl `.env` pored `docker-compose.yml`. Arhiva je šifrirana AES-256 algoritmom i mora se otvoriti programom 7-Zip (Windows Explorer je ne može otvoriti): `7z x .env-tajne.zip`.
2. Pokrenuti sve servise (API, Worker, RabbitMQ, SQL Server):

```bash
docker compose up -d --build
```

3. Provjeriti status i logove:

```bash
docker compose ps
docker compose logs -f api worker
```

4. Zaustavljanje:

```bash
docker compose down
```

Brisanje baze i ponovno kreiranje sa seed podacima:

```bash
docker compose down -v
docker compose up -d --build
```

API je dostupan na `http://localhost:5000`. Baza se kreira i puni test podacima automatski pri prvom pokretanju.

RabbitMQ management konzola je dostupna na `http://localhost:15672` (korisničko ime i lozinka iz `.env`). SQL Server je za ručno provjeravanje (npr. SSMS) dostupan na `localhost,14333` (korisnik `sa`, lozinka `SA_PASSWORD` iz `.env`).

TODO: dodati vrijeme potrebno za prvo pokretanje nakon mjerenja na čistoj mašini.

## Pokretanje Flutter aplikacija

Adresa API-ja se zadaje parametrom `--dart-define=API_BASE_URL`.

### Desktop (Windows)

```bash
cd apps/fittrack_desktop
flutter pub get
flutter run -d windows --dart-define=API_BASE_URL=http://localhost:5000
```

Release build:

```bash
flutter clean
flutter build windows --release --dart-define=API_BASE_URL=http://localhost:5000
```

Rezultat: `apps/fittrack_desktop/build/windows/x64/runner/Release/`

Prvi Windows build zahtijeva internet: paket `printing` (PDF izvještaji) tada preuzima biblioteku PDFium s GitHuba.

### Mobilna (Android emulator)

```bash
cd apps/fittrack_mobile
flutter pub get
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5000
```

Release build:

```bash
flutter clean
flutter build apk --release --dart-define=API_BASE_URL=http://10.0.2.2:5000
```

Rezultat: `apps/fittrack_mobile/build/app/outputs/flutter-apk/app-release.apk`

## Kredencijali za testiranje

| Kontekst | Korisničko ime | Lozinka | Uloga | Namjena |
|---|---|---|---|---|
| Desktop verzija | desktop | test | Admin | Prijava na desktop aplikaciju |
| Mobilna verzija | mobile | test | Klijent | Prijava na mobilnu aplikaciju |
| Administrator | admin | test | Admin | Administracija |
| Trener (verifikovan) | trainer | test | Trener | Glavni trener za demonstraciju |
| Trener (verifikovan) | trainer2 | test | Trener | Drugi trener u katalogu |
| Trener (na čekanju) | trainer_pending | test | Trener | Verifikacija trenera |
| Trener (na čekanju) | trainer_pending2 | test | Trener | Drugi zahtjev za verifikaciju |
| Trener (na čekanju) | trainer_pending3 | test | Trener | Treći zahtjev za verifikaciju |
| Trener (odbijen) | trainer_rejected | test | Trener | Odbijena verifikacija s razlogom |
| Klijent | client | test | Klijent | Glavni klijent za demonstraciju |
| Klijent | client2 | test | Klijent | Drugi klijent |
| Klijent | client3 | test | Klijent | Treći klijent |
| Deaktiviran klijent | client4 | test | Klijent | Deaktiviran račun, prijava je odbijena |

Svi test podaci se upisuju automatski pri pokretanju API-ja.

## Plaćanje (Stripe sandbox)

Plaćanje se testira Stripe test karticom:

| Polje | Vrijednost |
|---|---|
| Broj kartice | 4242 4242 4242 4242 |
| Datum isteka | bilo koji budući datum |
| CVC | bilo koja tri broja |

Plaćanje potvrđuje server provjerom kod Stripe-a, pa Stripe CLI nije potreban za testiranje.

TODO: opisati opcionalni Stripe webhook i PayPal sandbox, ako bude implementiran.

## Sistem preporuke

Opis algoritma preporuke kalorija nalazi se u fajlu [recommender-dokumentacija.md](recommender-dokumentacija.md).

Model se trenira pri prvom pokretanju API-ja i čuva u Docker volumeu `models`. Postavke `RECOMMENDER_MODEL_DIR` i `RECOMMENDER_TRAINING_DATA_PATH` nalaze se u `.env` (primjer u `.env.example`). Seed dodaje 34 dana unosa za korisnika `client`, pa se za njega odmah koristi model.

## Funkcionalnosti

TODO: kratak pregled funkcionalnosti po ulogama kada budu implementirane.
