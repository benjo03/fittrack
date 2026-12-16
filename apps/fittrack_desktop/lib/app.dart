import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'screens/home_shell.dart';
import 'screens/login_screen.dart';

const adminOnlyMessage =
    'Desktop aplikacija je namijenjena samo administratorima.';

class FitTrackDesktopApp extends StatefulWidget {
  const FitTrackDesktopApp({super.key, required this.session});

  final SessionController session;

  @override
  State<FitTrackDesktopApp> createState() => _FitTrackDesktopAppState();
}

class _FitTrackDesktopAppState extends State<FitTrackDesktopApp> {
  final _navigatorKey = GlobalKey<NavigatorState>();
  final _messengerKey = GlobalKey<ScaffoldMessengerState>();

  @override
  void initState() {
    super.initState();
    widget.session.addListener(_onSessionChanged);
  }

  @override
  void dispose() {
    widget.session.removeListener(_onSessionChanged);
    super.dispose();
  }

  void _onSessionChanged() {
    // Dialogs of the previous session must not stay on top of the login screen.
    if (widget.session.status == SessionStatus.signedOut) {
      _navigatorKey.currentState?.popUntil((route) => route.isFirst);
    }

    final notice = widget.session.takeNotice();
    if (notice != null) {
      _messengerKey.currentState
        ?..hideCurrentSnackBar()
        ..showSnackBar(_snackBar(notice));
    }
  }

  SnackBar _snackBar(String notice) {
    // Signed in, the message stays off the sidebar so it never covers "Odjava".
    final isSignedIn = widget.session.status == SessionStatus.signedIn;
    return SnackBar(
      content: Text(notice),
      behavior: SnackBarBehavior.floating,
      margin: EdgeInsets.fromLTRB(
        isSignedIn ? HomeShell.sidebarWidth + 16 : 16,
        0,
        16,
        16,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'FitTrack',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light(),
      darkTheme: AppTheme.dark(),
      themeMode: ThemeMode.light,
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      navigatorKey: _navigatorKey,
      scaffoldMessengerKey: _messengerKey,
      home: ListenableBuilder(
        listenable: widget.session,
        builder: (context, _) => switch (widget.session.status) {
          SessionStatus.restoring => const Scaffold(
            body: Center(child: CircularProgressIndicator()),
          ),
          SessionStatus.signedOut => LoginScreen(session: widget.session),
          SessionStatus.signedIn => HomeShell(session: widget.session),
        },
      ),
    );
  }
}

/// Shown instead of the application when it was started without the API address.
class MissingConfigurationApp extends StatelessWidget {
  const MissingConfigurationApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'FitTrack',
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: const Scaffold(
        body: Center(
          child: Text(
            'Adresa API-ja nije podešena. Pokrenite aplikaciju s parametrom '
            '--dart-define=API_BASE_URL=<adresa>.',
          ),
        ),
      ),
    );
  }
}
