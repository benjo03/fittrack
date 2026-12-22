# Sistem preporuke kalorija

FitTrack klijentu preporučuje dnevni unos kalorija i objašnjava kako je do njega došao. Preporuka ima dva koraka: procjenu kalorija za održavanje težine i prilagođavanje prema cilju. Preporuka je procjena, a ne medicinski savjet.

## Ulazni podaci

| Signal | Izvor u aplikaciji |
|---|---|
| Spol, datum rođenja, visina | Profil klijenta |
| Težina i uneseni unos kalorija po danu | Dnevnik zdravlja |
| Treninzi | Završeni treninzi |
| Cilj, ciljna težina i ciljni datum | Ekran cilja |

Spol u aplikaciji ima dvije vrijednosti, muški i ženski, i Harris-Benedict formula pokriva obje. Ako spol, datum rođenja ili visina nisu uneseni, ne računa se ništa: aplikacija navodi koja polja nedostaju i nudi otvaranje profila. Neka druga vrijednost spola u bazi tretira se kao neunesen spol. Bez ijednog unosa težine također nema broja, nego se traži unos u dnevnik. U oba slučaja preporuka se ne upisuje u bazu.

## Faza 1: Harris-Benedict (manje od 14 dana podataka)

Koristi se revidirana formula (Roza i Shizgal, 1984). `T` je težina u kg (posljednji unos), `V` visina u cm, `G` godine.

- Muškarci: `BMR = 88.362 + 13.397 * T + 4.799 * V - 5.677 * G`
- Žene: `BMR = 447.593 + 9.247 * T + 3.098 * V - 4.330 * G`

Održavanje = `BMR * faktor aktivnosti`, gdje faktor zavisi od broja završenih treninga u zadnjih 7 dana:

| Treninga | Faktor |
|---|---|
| 0 | 1.2 |
| 1 do 2 | 1.375 |
| 3 do 4 | 1.55 |
| 5 i više | 1.725 |

## Faza 2: ML.NET regresija (14 i više dana podataka)

Broj dana podataka je broj unosa u dnevniku u zadnjih 30 dana, od danas minus 29 dana do danas (po UTC datumu) (`RECOMMENDER_PHASE2_MIN_DAYS`, `RECOMMENDER_WINDOW_DAYS`).

### Features

| Feature | Izračun |
|---|---|
| Spol | 1 muški, 0 ženski |
| Godine, visina | Iz profila |
| Težina | Prosjek posljednje sedmice sa unosima |
| Prosječne kalorije | Prosjek sedmičnih prosjeka |
| Promjena težine sedmično | Nagib linearne regresije (najmanji kvadrati) težine po danima, puta 7 |
| Treninga sedmično | Završeni treninzi u pokrivenim danima * 7 / broj pokrivenih dana |

Pokriveni dani teku od prvog unosa u dnevniku unutar perioda do danas, najmanje 14 (prag za fazu 2), a najviše 30.

Sedmice se broje unazad od najnovijeg unosa. Za trend su potrebni unosi u najmanje dvije sedmice.

### Model

- Paket `Microsoft.ML`, regresija, trener SDCA (linearni model), jedna nit i fiksiran seed (220324), pa iste podatke prati ista predikcija.
- Pipeline: spajanje features, `NormalizeMeanVariance` centriran na prosjek, zatim SDCA (L2 = 0.00001, 200 iteracija).
- Evaluacija na izdvojenih 20% podataka: **RMSE 77,3 kcal, R² 0,9838**. Model koji se čuva zatim se trenira na svim redovima.

### Zaštita od loše predikcije

Ako se features ne mogu izračunati, model se ne može učitati ili pozvati, ili predikcija nije između 1200 i 5000 kcal, koristi se faza 1 i objašnjenje to kaže.

## Skup podataka za treniranje

**Podaci su sintetički.** Nijedan red ne opisuje stvarnu osobu. Skup je vlastiti rad autora projekta, bez vanjskih izvora podataka i licencnih ograničenja.

- Fajl: `src/FitTrack.Api/SeedData/Recommender/training-data.csv`, 5000 redova.
- Generator: `scripts/generate-training-data.cs`, seed 220324. Pokretanje iz korijenskog foldera: `dotnet run scripts/generate-training-data.cs`.

Rasponi (ravnomjerna raspodjela): godine 16 do 75, visina 160 do 200 cm (muškarci) i 150 do 185 cm (žene), indeks tjelesne mase 17 do 35 (iz njega težina), treninga sedmično 0 do 7, promjena težine -0,8 do 0,6 kg sedmično. `N(m, s)` je normalna raspodjela.

```
formula   = BMR(spol, težina, visina, godine) * faktor(zaokruženi broj treninga)
unos      = formula * N(1, 0.1) + promjena * 7700 / 7 + N(0, 100)      (ograničeno na 900 do 6000)
bilans    = unos - promjena * 7700 / 7
održavanje = 0.6 * bilans + 0.4 * formula + N(0, 60)
```

Oznaka (label) tako prati energetski bilans (unos umanjen za energiju promjene težine) zajedno s tjelesnim faktorima i aktivnošću, uz šum.

## Objašnjenje predikcije

Za svaku predikciju ML.NET `CalculateFeatureContribution` daje doprinos svakog features. Zbir doprinosa i bias-a modela jednak je predikciji. Pošto su vrijednosti centrirane na prosjek skupa, doprinos se čita kao odstupanje od prosječne osobe. Prikazuju se tri najveća doprinosa, zaokružena na 10 kcal, npr. "Prosječni unos od 2900 kcal povećava procjenu za 210 kcal." Objašnjenje to i kaže: utjecaj faktora računa se u odnosu na prosjek podataka za treniranje. Vrijednost koja se zaokruži na nulu ne piše se s minusom.

## Prilagođavanje cilju

Računa se u kodu povrh procjene održavanja; model se za to ne trenira.

| Situacija | Preporuka |
|---|---|
| Cilj nije odabran ili je održavanje | Održavanje |
| Ciljna težina i datum u budućnosti | `kg do cilja * 7700 / dana do datuma`, kao deficit ili suficit |
| Nema ciljne težine i datuma | Standardno: deficit 500 ili suficit 300 kcal |
| Datum je prošao ili je danas, a cilj nije dostignut (za današnji datum poruka to i kaže) | Standardno: deficit 500 ili suficit 300 kcal |
| Ciljna težina je dostignuta | Održavanje, uz prijedlog da se promijeni cilj |

**Sigurnosna pravila.** Deficit se ne preporučuje mlađima od 18 godina, kada je trenutni indeks tjelesne mase ispod 18,5 ili kada bi ciljna težina značila indeks ispod 18,5. Tada se prikazuje održavanje i razlog.

**Ograničenja.** Tempo je najviše 0,75 kg sedmično za mršavljenje (825 kcal dnevno) i 0,5 kg sedmično za dobivanje (550 kcal dnevno). Preporuka nikada ne ide ispod 1500 kcal za muškarce i 1200 kcal za žene, ni uz standardne vrijednosti. Ako zbog ograničenja ciljni datum nije dostižan, objašnjenje to kaže i navodi realniji datum. On se računa iz preporučenih kalorija, dakle nakon ograničenja i zaokruživanja: `kg do cilja * 7700 / dnevna razlika` dana od danas, zaokruženo naviše.

Ako je i samo održavanje na minimumu ili ispod njega, deficit nije moguć pa realniji datum ne postoji. Objašnjenje tada sadrži zasebnu rečenicu: "Ciljni datum nije realan: uz najmanji siguran unos se ciljna težina ne može dostići samo ishranom."

**Minimum iznad održavanja.** Kada je procjena održavanja ispod minimuma, preporuka je viša od održavanja. Tada se ne piše da je prikazano održavanje: poruke za cilj bez odabira, održavanje, sigurnosna pravila, dostignutu težinu i standardni deficit kažu da je preporuka najmanji siguran unos, viši od procjene održavanja.

**Premala promjena.** Ako postoje ciljna težina i datum, a dnevna razlika se zaokruži na 0 kcal, objašnjenje kaže da je potrebna promjena premala da bi se vidjela u dnevnim kalorijama.

**Poznato ograničenje.** Upozorenje o datumu daje se samo kada su tempo ograničili maksimum ili minimum. Zaokruživanje na 10 kcal može datum pomjeriti za nekoliko dana (kod vrlo malih deficita i više), bez upozorenja.

Brojevi se zaokružuju na 10 kcal: procjena održavanja naniže, a preporuka prema održavanju.

## Kada se preporuka računa

- Pri otvaranju početnog ekrana (`GET /recommendations/current`), pa promjene profila i treninga ulaze odmah.
- Nakon što se sačuva unos u dnevnik (dodavanje, izmjena, brisanje) ili cilj. Računa se tek kada je snimanje potvrđeno; greška se upisuje u log i ne poništava snimanje.

Novi red u tabeli `CalorieRecommendations` nastaje samo kada se rezultat razlikuje od posljednjeg. Poređenje i upis za jednog korisnika idu redom (`sp_getapplock` unutar transakcije), pa istovremeni zahtjevi ne upisuju isti red dva puta.

## Model fajl

Model se trenira pri prvom pokretanju i čuva u folderu `RECOMMENDER_MODEL_DIR` (Docker volume `models`, `/app/models`). Naredna pokretanja ga učitavaju. Ime fajla sadrži hash skupa podataka, pipeline-a i postavki trenera (seed, L2, broj iteracija), pa se nakon njihove promjene model ponovo trenira. Model se ponovo trenira i kada se fajl ne može učitati. Ako se ne može sačuvati, ostaje u memoriji i u log se upisuje upozorenje. Putanja do skupa je `RECOMMENDER_TRAINING_DATA_PATH`.
