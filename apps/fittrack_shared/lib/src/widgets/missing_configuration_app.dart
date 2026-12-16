import 'package:material_ui/material_ui.dart';

import '../localization/app_localization.dart';
import '../theme/app_theme.dart';

/// Shown instead of the application when it was started without the API address.
class MissingConfigurationApp extends StatelessWidget {
  const MissingConfigurationApp({super.key, required this.themeMode});

  final ThemeMode themeMode;

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'FitTrack',
      theme: AppTheme.light(),
      darkTheme: AppTheme.dark(),
      themeMode: themeMode,
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: const Scaffold(
        body: Center(
          child: Padding(
            padding: EdgeInsets.all(24),
            child: Text(
              'Adresa API-ja nije podešena. Pokrenite aplikaciju s parametrom '
              '--dart-define=API_BASE_URL=<adresa>.',
            ),
          ),
        ),
      ),
    );
  }
}
