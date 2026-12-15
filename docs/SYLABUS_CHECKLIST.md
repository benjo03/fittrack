# Sylabus checklist: Razvoj softvera II (FitTrack)

Svaki korak iz MASTER_PLAN.md završava prolaskom kroz relevantne stavke. Oznaka u zagradi je poglavlje u SYLABUS.md.

## A. Arhitektura i Docker (3.2)
- [ ] Glavni API i zaseban Worker projekat s vlastitim Dockerfile-om
- [ ] Worker nije BackgroundService/Hangfire unutar API-ja
- [ ] API šalje poruke na RabbitMQ, Worker ih prima i izvršava stvaran posao (e-mail)
- [ ] `docker-compose.yml` sadrži API, Worker, RabbitMQ i bazu, svi mrežno povezani
- [ ] Svi image tagovi eksplicitno verzionisani (bez `latest`)
- [ ] `docker compose up` radi bez ikakvih ručnih izmjena koda
- [ ] Dovoljno log informacija za reprodukciju grešaka
- [ ] Worker: `AsyncEventingBasicConsumer`, retry s eksponencijalnim backoffom, bez praznih catch blokova (A.1)
- [ ] Jedna RabbitMQ konekcija za publish (singleton), ne nova po pozivu (A.1)

## B. Konfiguracija (3.3)
- [ ] Sve tajne i postavke u `.env` (RabbitMQ, SMTP, Stripe/PayPal ključevi, JWT, connection string, API putanja)
- [ ] Ništa hardkodirano u kodu ni u `appsettings.json`
- [ ] Konfiguracija centralizirana, bez dupliranja vrijednosti
- [ ] Flutter: `--dart-define=API_BASE_URL` i `String.fromEnvironment('API_BASE_URL')`
- [ ] Android koristi `10.0.2.2`, Windows `localhost`

## C. Baza (3.1)
- [ ] Baza se zove `220324`
- [ ] Najmanje 10 tabela bez referentnih
- [ ] Sve FK definisane u EF konfiguraciji, referencijalni integritet
- [ ] NOT NULL na obaveznim poljima, usklađeno s UI
- [ ] Referentni podaci kao FK tabele (ne string polja)
- [ ] Modeli, DTO i request objekti konzistentni (npr. `CityId` svuda)
- [ ] Seed konzistentan (isti hash format u HasData i runtime seederu), s dovoljno zapisa i slikama
- [ ] Brisanje blokirano kad zapis koriste drugi entiteti, uz jasnu poruku
- [ ] Nema suvišnih tabela bez funkcije
- [ ] Tabela Notifications postoji (status, naslov, tekst, datum)
- [ ] Users ima `HeightCm`

## D. Kod backenda (3.4, 8.1, 8.2, A.4, A.5)
- [ ] Controller → Service → DbContext, bez poslovne logike u kontrolerima
- [ ] Servisi registrovani kao Scoped
- [ ] DTO-i umjesto Entity objekata, bez `dynamic`
- [ ] Više `SaveChangesAsync` u jednoj operaciji u eksplicitnoj transakciji
- [ ] Custom izuzeci + middleware/filter za mapiranje na HTTP statuse
- [ ] Klijent ne dobija stack trace ni interne detalje, greške se loguju (`ILogger<T>`)
- [ ] Enumi/konstante umjesto magic brojeva; role u statičkoj klasi
- [ ] `IHttpContextAccessor` u servisima, `IHttpClientFactory` za HTTP
- [ ] CORS jednom i s eksplicitnim origin-ima; nema duplih registracija u `Program.cs`
- [ ] Nema template ostataka, mrtvog koda, neiskorištenih importa, zakomentarisanog koda
- [ ] Nema `NotImplementedException` ni "razmišljanja naglas" komentara
- [ ] async/await kroz cijeli stack, bez `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, `Thread.Sleep`
- [ ] Nema N+1 upita (Include/GroupBy/batch); filtriranje u bazi, ne u memoriji
- [ ] `IMemoryCache` za podatke koji se učitavaju na svaki request
- [ ] Svuda `DateTime.UtcNow`
- [ ] `using` za disposable objekte
- [ ] Svaki list endpoint ima paginaciju s maksimalnim `PageSize`
- [ ] List endpointi ne vraćaju velike podatke (base64, PDF)

## E. Autentifikacija i autorizacija (5, A.3)
- [ ] JWT s validacijom potpisa
- [ ] `[Authorize]` na svim kontrolerima s korisničkim podacima; `[AllowAnonymous]` samo login/register
- [ ] Admin endpointi: `[Authorize(Roles = "Admin")]`, nazivi rola isti kao u seedu
- [ ] `userId` uvijek iz JWT-a, nikad iz rute/body-ja; korisnik mijenja samo svoje
- [ ] Register ne prima role/isAdmin
- [ ] Logout invalidira token na serveru
- [ ] Login ide kroz POST body
- [ ] Upload/download ima autorizaciju i ownership provjeru
- [ ] SignalR ChatHub provjerava da je korisnik učesnik konverzacije
- [ ] Upload provjerava MIME i magic bytes
- [ ] Hash lozinki: bcrypt/Argon2/PBKDF2; kodovi i tokeni kroz `RandomNumberGenerator`
- [ ] Reset tokeni imaju istek i nisu u plain textu
- [ ] Dev/test endpointi zaštićeni `IsDevelopment()` ili uklonjeni
- [ ] README ima korake pokretanja i tabelu kredencijala: `desktop/test`, `mobile/test`, po jedan nalog za svaku ulogu (`admin`, `trainer`, `client`, lozinka `test`)

## F. Validacija i UI (4, 6)
- [ ] Server-side validacija svih unosa, i na edit formama
- [ ] Poruke navode format i ograničenja, prikazane ispod polja
- [ ] E-mail i telefon imaju validaciju formata
- [ ] Edit korisnika ne traži novu lozinku; "Izmijeni lozinku" opcija; admin ne unosi staru lozinku; korisnik potvrđuje staru
- [ ] Poruke o uspjehu su konkretne (ne "Success")
- [ ] Dropdown liste iz baze; DateTime picker za datume; switch/checkbox za bool
- [ ] Nakon snimanja forma se očisti ili vodi na listu s novim zapisom na vrhu, bez ručnog osvježavanja
- [ ] Nigdje se ne prikazuju ID vrijednosti; many-to-many prikazi bez ID-ova
- [ ] Slike uz entitete koji ih imaju (npr. vježbe) na listama, do 50% forme
- [ ] Confirmation dialog za brisanje, plaćanje, otkazivanje
- [ ] Dugme "Back" i "X" za zatvaranje
- [ ] Nedostupne akcije disabled s objašnjenjem
- [ ] Forma se ne otvara ako preduslov nije ispunjen (npr. nema zapisa u FK tabeli)
- [ ] Nema kontrola bez funkcionalnosti

## G. Desktop (2.2)
- [ ] Modul za izvještavanje s najmanje 2 PDF izvještaja (preuzimanje i ispis)
- [ ] Svaki pregled ima bar jedan parametar pretrage
- [ ] CRUD formi za sve referentne podatke
- [ ] Verifikacija trenera od strane admina

## H. Mobilna aplikacija (2.3, A.2)
- [ ] Pregled usluga/planova, historija aktivnosti klijenta
- [ ] Detalji zapisa; bar jedna master-details forma
- [ ] Pregled i izmjena profila (lični podaci, slika)
- [ ] Reset lozinke
- [ ] Prototipi mobilnih ekrana u prijavi najviše pola A4 (oko 14 cm)
- [ ] HTTP 401 obrađen (redirect na login ili refresh token)
- [ ] `Future.wait` za paralelne pozive; bez base64 dekodiranja u `build`
- [ ] Greške sa servera prikazane korisniku, ne generička poruka

## I. Poslovna logika (7)
- [ ] ClientPlan: Pending → Confirmed → Cancelled/Completed, centralizirana state machine logika
- [ ] TrainerVerification: Pending → Verified/Rejected
- [ ] Hard delete umjesto promjene statusa se ne koristi
- [ ] Provjere poslovnih pravila pri promjeni statusa; nema otkazivanja plaćenog bez refunda
- [ ] Unique provjera za duplikate (isti klijent + isti plan)
- [ ] Audit trag: ko, kada, razlog
- [ ] Otkazivanje za klijenta i admina; odbijanje s razlogom i notifikacijom

## J. Plaćanje (2.3, 7.1)
- [ ] Stvarni sandbox: Stripe, plus PayPal po napomeni profesora (iza `IPaymentService`)
- [ ] Plaćanje potvrđuje server (webhook ili server-side verifikacija), ne klijent
- [ ] Idempotentna potvrda plaćanja
- [ ] Spriječeno dvostruko plaćanje iste stavke
- [ ] UI prelazi u "Plaćeno", `IsPaid` u DTO-u, dugme nestaje
- [ ] Plaćanje in-app (PaymentSheet ili deep link povratak)
- [ ] Refund na osnovu stvarno naplaćenog iznosa
- [ ] Server određuje iznos iz kataloga, ne vjeruje cijeni klijenta

## K. Notifikacije i obavijesti (7.2)
- [ ] Notifikacije: status pročitano/nepročitano, naslov, tekst, datum, "označi pročitano"
- [ ] Auto-refresh (SignalR ili polling), bez ručnog osvježavanja
- [ ] Notifikacije za sve relevantne događaje (kupovina, potvrda, otkazivanje, refund, verifikacija trenera, nova poruka)
- [ ] Obavijesti (news): naslov, tekst, slika, datum

## L. Recommender (2.4)
- [ ] Faza 1 (Harris-Benedict) i faza 2 (klizni prozor 30 dana, regresija) kako je opisano
- [ ] Preporuka objašnjava zašto (tekst objašnjenja)
- [ ] Svi prikupljeni signali se zaista koriste
- [ ] Ulazni podaci (težina, kalorije, treninzi) stvarno se upisuju u aplikaciji
- [ ] `recommender-dokumentacija.md` u repozitoriju i usklađen s kodom
- [ ] Provjereno s profesorom da li je ML.NET potreban

## M. Predaja (9)
- [ ] Javni GitHub repozitorij s ispravnim `.gitignore`, kompletan izvorni kod
- [ ] README ažuran i tačan
- [ ] `flutter clean` + `flutter build apk --release` i `flutter build windows --release` urađeni
- [ ] Jedna ZIP arhiva `fit-build-20gg-mm-dd.zip` (APK + Windows Release folder)
- [ ] `.env` zamijenjen šifriranim ZIP-om (`.env-tajne.zip`), bez `.env` u repou i u releaseu
- [ ] Release prvo kao draft, immutable release uključen u Settings prije objave, zatim Publish
- [ ] Na DL: link na tačan tag (`releases/tag/...`, ne `latest`) i šifra za `.env` ZIP
- [ ] Testirano na čistom okruženju (AVD i Windows), bez izmjena koda
- [ ] Ažurirani dokument prijave (PayPal, prototipi do pola A4) priložen uz rad
