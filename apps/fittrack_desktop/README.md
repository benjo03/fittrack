# FitTrack desktop

Flutter Windows aplikacija za administratora. Backend mora biti pokrenut (vidjeti README u korijenu repozitorija).

Za build su potrebni Visual Studio s workloadom "Desktop development with C++" i uključen Windows Developer Mode (Settings > System > For developers).

```bash
flutter pub get
flutter run -d windows --dart-define=API_BASE_URL=http://localhost:5000
```

Release build:

```bash
flutter build windows --release --dart-define=API_BASE_URL=http://localhost:5000
```

Parametar `--dart-define=API_BASE_URL` je obavezan i za release build: adresa se ugrađuje prilikom builda. Bez njega aplikacija samo prikazuje poruku da adresa API-ja nije podešena.

Prijava: `desktop` / `test`.
