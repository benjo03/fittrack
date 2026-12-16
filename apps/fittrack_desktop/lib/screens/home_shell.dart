import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'home_screen.dart';

/// Side navigation around a nested navigator, so it stays on pushed pages.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key, required this.session});

  static const sidebarWidth = 240.0;

  final SessionController session;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  final _contentKey = GlobalKey<NavigatorState>();
  bool _isLoggingOut = false;

  Future<void> _logout() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Odjava',
      message: 'Da li ste sigurni da se želite odjaviti?',
      confirmLabel: 'Odjavi se',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isLoggingOut = true);
    await widget.session.logout();
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      body: Row(
        children: [
          SizedBox(
            width: HomeShell.sidebarWidth,
            child: Material(
              color: theme.colorScheme.surfaceContainer,
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text('FitTrack', style: theme.textTheme.headlineSmall),
                    const SizedBox(height: 24),
                    ListTile(
                      leading: const Icon(Icons.home_outlined),
                      title: const Text('Početna'),
                      selected: true,
                      onTap: () => _contentKey.currentState?.popUntil(
                        (route) => route.isFirst,
                      ),
                    ),
                    const Spacer(),
                    Text(
                      widget.session.user?.fullName ?? '',
                      style: theme.textTheme.titleSmall,
                    ),
                    const SizedBox(height: 8),
                    DisabledWithReasonButton(
                      onPressed: _logout,
                      disabledReason: _isLoggingOut
                          ? 'Odjava je u toku.'
                          : null,
                      child: const Text('Odjava'),
                    ),
                  ],
                ),
              ),
            ),
          ),
          Expanded(
            child: Navigator(
              key: _contentKey,
              onGenerateRoute: (settings) => MaterialPageRoute<void>(
                settings: settings,
                builder: (context) => const HomeScreen(),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
