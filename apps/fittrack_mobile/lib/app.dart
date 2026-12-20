import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'screens/home_shell.dart';
import 'screens/login_screen.dart';

const mobileRolesMessage =
    'Mobilna aplikacija je namijenjena trenerima i klijentima.';

class FitTrackMobileApp extends StatefulWidget {
  const FitTrackMobileApp({
    super.key,
    required this.session,
    required this.accounts,
    required this.client,
  });

  final SessionController session;
  final AccountService accounts;
  final ApiClient client;

  @override
  State<FitTrackMobileApp> createState() => _FitTrackMobileAppState();
}

class _FitTrackMobileAppState extends State<FitTrackMobileApp> {
  final _navigatorKey = GlobalKey<NavigatorState>();
  final _messengerKey = GlobalKey<ScaffoldMessengerState>();
  late SessionStatus _status = widget.session.status;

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
    // Pages and dialogs opened before signing in or out must not stay on top.
    if (widget.session.status != _status) {
      _status = widget.session.status;
      _navigatorKey.currentState?.popUntil((route) => route.isFirst);
    }

    final notice = widget.session.takeNotice();
    if (notice != null) {
      _messengerKey.currentState
        ?..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(notice)));
    }
  }

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'FitTrack',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light(),
      darkTheme: AppTheme.dark(),
      themeMode: ThemeMode.dark,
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
          SessionStatus.signedOut => LoginScreen(
            session: widget.session,
            accounts: widget.accounts,
          ),
          SessionStatus.signedIn => HomeShell(
            session: widget.session,
            client: widget.client,
          ),
        },
      ),
    );
  }
}
