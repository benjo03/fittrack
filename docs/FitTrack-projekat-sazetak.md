# FitTrack: sažetak projekta

Seminarski rad iz predmeta Razvoj softvera II (FIT). Autor: Benjamin Muratović, IB220324, samostalna izrada. Baza se zove `220324` (broj indeksa bez prefiksa IB). Rok za izradu: oko dva mjeseca.

## 0. Komentar profesora na prijavu (tema uslovno odobrena)

Dobijene napomene:
1. Dodati mogućnost plaćanja putem payment servisa kao što je PayPal.
2. Visina prototipa forme mobilne aplikacije ne smije biti veća od polovine A4 stranice (oko 14 cm).
3. Tema je uslovno odobrena. Ažurirani dokument prijave postaviti uz postavljanje završenog rada.

Odluke i posljedice:
- Plaćanje ide iza sučelja `IPaymentService`. Stripe je glavna implementacija (već u prijavi), PayPal (Orders API, sandbox) je druga. Prije implementacije PayPala poslati profesoru kratak upit da li je Stripe dovoljan.
- Tabela Payments treba polje `Provider` (Stripe/PayPal) i opći `ExternalPaymentId` i `ExternalRefundId` umjesto Stripe-specifičnih polja.
- Slike mobilnih ekrana u dokumentu prijave smanjiti na visinu najviše 14 cm.
- Ažurirani dokument prijave ide u završni release uz build ZIP i `.env` ZIP.

## 0.1 Dodatni zahtjevi iz sylabusa koji nisu bili u prvoj verziji

- Obavijesti (news): naslov, tekst, slika, datum. Potrebna je zasebna tabela News i admin forma za nju.
- Notifikacije: tabela Notifications (pročitano/nepročitano, "označi pročitano", auto-refresh preko SignalR-a), za sve relevantne događaje.
- Logout mora invalidirati token na serveru (blacklist ili verzija tokena).
- Audit trag za promjene statusa: ko, kada, razlog.
- Desktop: najmanje dva PDF izvještaja i bar jedan parametar pretrage na pregledima.
- Mobilna: najmanje jedna master-details forma; obrada HTTP 401 (redirect na login ili refresh token).
- README: tabela kredencijala (`desktop/test`, `mobile/test`, po jedan nalog za svaku ulogu, lozinka `test`).
- Worker: `AsyncEventingBasicConsumer`, retry s eksponencijalnim backoffom, singleton RabbitMQ konekcija.
- Svi image tagovi u docker-compose.yml verzionisani; API, Worker, RabbitMQ i baza svi u compose fajlu.
- Predaja: immutable release, ZIP `fit-build-20gg-mm-dd.zip`, `.env-tajne.zip` uz šifru na DL, link na tačan tag.

Puni tekst pravila je u SYLABUS.md, a provjera po koracima u SYLABUS_CHECKLIST.md.

## 1. Ideja

Aplikacija spaja logiranje treninga (kao Hevy), praćenje težine i kalorija s personaliziranom preporukom i vezu klijenta s personalnim trenerom. Trener kreira i prodaje trening planove, klijent ih kupuje, logira treninge i prati napredak, a trener prilagođava kupljeni plan kroz chat.

## 2. Uloge

- **Admin** (samo desktop): upravlja bazom vježbi, referentnim podacima, verifikuje trenere, gleda korisnike, planove i izvještaje.
- **Trener** (mobilna): registruje se, čeka verifikaciju, kreira planove, prati klijente, komunicira kroz chat, direktno uređuje plan klijenta.
- **Klijent** (mobilna): pregleda i kupuje planove, logira treninge (iz plana ili custom), unosi težinu i kalorije, prati grafove, ocjenjuje trenera nakon završetka plana.

## 3. Funkcionalnosti

### Desktop (admin)
- Lista vježbi s pretragom i filterima (mišićna grupa, oprema), dodavanje, uređivanje, soft delete (blokiran ako je vježba u aktivnom planu, uz jasnu poruku)
- Verifikacija trenera: tabovi Pending / Verified / Rejected, odbijanje traži razlog
- Pregled korisnika, planova i ClientPlan zapisa
- Dashboard: ukupan prihod, aktivni planovi, treneri, klijenti, graf prihoda, top treneri po prihodu
- Najmanje dva PDF izvještaja (prihodi; aktivnost korisnika), za preuzimanje i ispis
- CRUD referentnih podataka: mišićne grupe, tipovi opreme, split tipovi

### Mobilna (trener)
- Kreiranje plana: naziv, split tip, trajanje u sedmicama, cijena, treninzi (dani), vježbe sa setovima, ponavljanjima i RIR-om, promjena redoslijeda
- Dashboard klijenata: napredak kroz plan, trend težine, indikator nepročitanih poruka
- Pregled health loga klijenta
- Chat s klijentom u kontekstu plana (SignalR)
- Izmjena plana klijenta direktno (kao u Hevy: edit, pomjeri vježbu, save)

### Mobilna (klijent)
- Pregled planova s filterom po split tipu (PPL, Upper Lower, Full Body, Bro Split), trajanju i cijeni; prikaz ocjene trenera, sortiranje utiče ocjena
- Kupovina plana kroz Stripe PaymentSheet ili PayPal (iza `IPaymentService`), otkazivanje s refundom
- Aktivni trening: unos kilaže, ponavljanja i RIR-a po setu, rest timer, dodavanje vježbi van plana
- Historija treninga (master-details: trening, vježbe, setovi)
- Grafovi: težina kroz vrijeme, volumen po mišićnoj grupi, lični rekordi
- Health log: dnevna težina i kalorije, cilj (mršavljenje / održavanje / dobivanje mase), preporuka s obrazloženjem
- Ocjena trenera (1 do 5) samo kad je plan Completed
- Custom vježbe: korisnik dodaje vježbu koje nema na listi, vidljiva samo njemu (`IsCustom`, `CreatedBy`, filter `IsCustom = false OR CreatedBy = currentUserId`), bez state machinea i bez odobravanja

## 4. Model baze (SQL Server, EF Core, Code First)

Glavne tabele (15): Users, TrainerVerifications, Plans, PlanWorkouts, PlanExercises, ClientPlans, WorkoutLogs, WorkoutLogExercises, Sets, HealthLogs, UserGoals, CalorieRecommendations, Messages, Payments, Reviews.

Referentne tabele: Exercises (uz `IsCustom`, `CreatedBy`), MuscleGroups, EquipmentTypes, SplitTypes.

Ključna polja:
- ClientPlans: Status, StartDate, EndDate, CancellationReason, ApprovedBy, ApprovedAt, CreatedAt
- Payments: Amount, Status (Pending, Completed, Refunded), Provider (Stripe/PayPal), ExternalPaymentId, ExternalRefundId, PaidAt, RefundedAt
- CalorieRecommendations: RecommendedCalories, MaintenanceCalories, GoalType, Explanation, DataPointsUsed, GeneratedAt
- Reviews: unique po ClientPlanId

### Propusti koje treba ispraviti u modelu
- **Nedostaje tabela Notifications** (naslov, tekst, datum, IsRead, UserId). Sylabus je traži eksplicitno (sekcija 7.2).
- **Users nema visinu** (`HeightCm`), a treba za Harris-Benedict. Gender i DateOfBirth već postoje.
- Sylabus zahtijeva da forme ne prikazuju ID-ove i da su svi FK definisani kroz EF konfiguraciju.

## 5. State machine tokovi

1. **ClientPlan**: Pending → Confirmed → Cancelled / Completed. Centralizovana logika s dozvoljenim prelazima, audit trag (ko, kada), otkazivanje s razlogom i notifikacijom, ne otkazuje se plaćeno bez refund toka.
2. **TrainerVerification**: Pending → Verified / Rejected, odbijanje traži razlog, šalje se email.

Provjere na backendu: recenzija samo nakon Completed, duplikati (isti klijent + isti plan), preduslovi.

## 6. Sistem preporuke kalorija ("Adaptive Maintenance Estimation")

- **Faza 1** (manje od 14 dana podataka): Harris-Benedict, faktor aktivnosti iz broja treninga u zadnjih 7 dana (0 = 1.2; 1-2 = 1.375; 3-4 = 1.55; 5+ = 1.725). Korisniku se kaže da je riječ o formuli.
- **Faza 2** (14 i više dana): sliding window preko zadnjih 30 dana, sedmični prosjeci kalorija i težine, linearna regresija; procjena maintenancea; korekcija `maintenance = avg_calories - (avg_weight_change * 7700 / period_days)`. Deficit ili suficit prema cilju.
- Svaka preporuka ima tekstualno obrazloženje (broj analiziranih dana, maintenance, deficit/suficit).
- Svi signali moraju se stvarno unositi i koristiti: kalorije, težina, broj treninga, cilj, spol, dob, visina.
- Regeneriše se nakon svakog novog health log unosa.
- Obavezan fajl `recommender-dokumentacija.md` u repozitoriju; implementacija mora tačno odgovarati opisu.

**Otvoreno pitanje:** da li je ML.NET obavezan. Sylabus to ne navodi. Ako profesor na nastavi zahtijeva ML.NET, faza 2 se zamjenjuje regresijskim modelom (npr. SDCA) uz zadržanu fazu 1 kao cold-start. Provjeriti prije implementacije.

## 7. Tehnički zahtjevi iz sylabusa (kratka kontrolna lista)

**Arhitektura i konfiguracija**
- C# backend, Flutter desktop (Windows) i mobilna (Android) aplikacija, posljednje verzije
- Mikroservisi: glavni API + zaseban Worker projekat s vlastitim Dockerfile-om, RabbitMQ kao broker; Worker obavlja stvaran posao (email), ne samo logiranje. Hangfire i BackgroundService unutar API-ja ne važe.
- `docker-compose.yml` sa svim servisima (API, Worker, RabbitMQ, baza), eksplicitni tagovi slika (ne `latest`)
- Sve tajne i konfiguracija u `.env` (RabbitMQ, SMTP, Stripe key, JWT key, connection string, API putanja), ne u kodu ni u `appsettings.json`; `.env` se predaje kao šifrirani ZIP
- Flutter: `--dart-define=API_BASE_URL`, čitanje preko `String.fromEnvironment`
- Baza minimalno 10 tabela bez referentnih, seed s dovoljno podataka (i slikama), ime baze = broj indeksa bez IB
- RabbitMQ: singleton konekcija, `AsyncEventingBasicConsumer`, retry s eksponencijalnim backoffom, bez praznih catch blokova

**API**
- JWT s validacijom potpisa, `[Authorize]` svuda osim login/register, `[Authorize(Roles = "Admin")]` na admin endpointima, nazivi rola u seedu = nazivi u atributima
- userId se uzima iz tokena, ne iz rute ili body-ja; register ne prima role
- Kontroler → servis → DbContext (kontroler ne pristupa DbContextu), servisi Scoped, DTO umjesto entiteta, bez `dynamic`
- Custom exceptioni (`NotFoundException`, `BusinessException`) + middleware, klijentu nikad stack trace
- Paginacija na svakom list endpointu s maksimalnim PageSize, filteri i pretraga
- Async/await kroz cijeli stack (bez `.Result`, `.Wait()`), bez N+1 upita, `ILogger<T>` umjesto `Console.WriteLine`, `DateTime.UtcNow` svuda
- Višestruki `SaveChangesAsync` u jednoj operaciji idu u transakciju
- Hashiranje lozinki: bcrypt, Argon2 ili PBKDF2; kodovi i tokeni preko `RandomNumberGenerator`
- Upload datoteka: validacija MIME tipa i magic bytes, autorizacija i ownership provjera
- ChatHub provjerava da je korisnik učesnik razgovora
- Logout invalidira token na serveru
- CORS definisan jednom s eksplicitnim originima

**Plaćanje (Stripe sandbox, stvarna integracija)**
- Plaćanje se finalizira na serveru (webhook `payment_intent.succeeded`), klijent nikad ne evidentira uspjeh
- Idempotentan confirm, zabrana dvostrukog plaćanja iste stavke, `IsPaid` u response DTO-u, in-app PaymentSheet
- Server određuje iznos, refund na osnovu stvarno naplaćenog iznosa

**Notifikacije**
- Status pročitano/nepročitano, naslov, tekst, datum, "označi pročitano", auto-refresh (SignalR ili polling), za sve relevantne događaje (kupovina, otkazivanje, promjena statusa, plaćanje, poruka)

**UI i validacija**
- Dropdown puni podacima iz baze, DateTime picker za datume, checkbox/switch za bool, ID-ovi se ne prikazuju
- Validacija i na edit formama, jasne poruke ispod polja s formatom, bez zahtijevanja nove lozinke pri uređivanju korisnika
- Confirmation dialog za brisanje, plaćanje i otkazivanje; Back dugme; disabled stanje s objašnjenjem
- Slika uz naziv entiteta na list prikazima
- Kod bez mrtvog koda, template ostataka (npr. `WeatherForecastController`), zakomentarisanih blokova i `NotImplementedException`

**Predaja**
- Javni GitHub repozitorij s ispravnim `.gitignore`, README s koracima pokretanja i kredencijalima (desktop / mobile, lozinka `test`, po jedan korisnik za svaku ulogu)
- GitHub Release (immutable, prvo draft): ZIP `fit-build-gggg-mm-dd.zip` s `app-release.apk` i Windows `Release` folderom; bez `.env`-a
- Na DL: link na tačan release tag (ne `releases/latest`) i šifra za `.env` ZIP
- Build testirati van razvojnog okruženja prije predaje (Android: `10.0.2.2`, Windows: `localhost`)

## 8. Mockupi (generisani u Google Stitchu, tamna tema, cyan akcent #00dbe9, Sora i Space Grotesk)

Mobilna: Plans, Active Workout, Health Log, New Fitness Plan, My Clients, Chat.
Desktop: Exercises, Add New Exercise, Trainer Verification, Dashboard, Reference Data.

Prijava (docx) je urađena po uzoru na odobrenu prijavu IB220207: naslovnica, Uvod, Opis aplikacije, Mobilna aplikacija, Desktop aplikacija, Sistem preporuke, Zaključak.

## 9. Odbrana

Na odbrani se traži implementacija i objašnjenje dijelova API-ja, desktopa i mobilne aplikacije. Svaki dio koda treba razumjeti, ne samo da radi.
