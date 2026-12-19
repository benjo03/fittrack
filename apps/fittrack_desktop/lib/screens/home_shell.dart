import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'home_screen.dart';
import 'reference_data_labels.dart';
import 'reference_data_screen.dart';

/// Side navigation around a nested navigator, so it stays on pushed pages.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key, required this.session, required this.client});

  static const sidebarWidth = 240.0;

  final SessionController session;
  final ApiClient client;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  final _contentKey = GlobalKey<NavigatorState>();
  bool _isLoggingOut = false;
  int _selected = 0;

  late final List<_Destination> _destinations = [
    _Destination(
      title: 'Početna',
      icon: Icons.home_outlined,
      build: () => const HomeScreen(),
    ),
    _Destination(
      title: ReferenceDataLabels.muscleGroups.title,
      icon: Icons.accessibility_new_outlined,
      build: () => ReferenceDataScreen(
        service: ReferenceDataService(
          widget.client,
          ReferenceDataLabels.muscleGroups.path,
        ),
        labels: ReferenceDataLabels.muscleGroups,
      ),
    ),
    _Destination(
      title: ReferenceDataLabels.equipmentTypes.title,
      icon: Icons.fitness_center_outlined,
      build: () => ReferenceDataScreen(
        service: ReferenceDataService(
          widget.client,
          ReferenceDataLabels.equipmentTypes.path,
        ),
        labels: ReferenceDataLabels.equipmentTypes,
      ),
    ),
    _Destination(
      title: ReferenceDataLabels.splitTypes.title,
      icon: Icons.view_week_outlined,
      build: () => ReferenceDataScreen(
        service: ReferenceDataService(
          widget.client,
          ReferenceDataLabels.splitTypes.path,
        ),
        labels: ReferenceDataLabels.splitTypes,
      ),
    ),
  ];

  void _select(int index) {
    setState(() => _selected = index);
    _contentKey.currentState?.pushAndRemoveUntil(
      MaterialPageRoute<void>(builder: (_) => _destinations[index].build()),
      (_) => false,
    );
  }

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
                    for (var i = 0; i < _destinations.length; i++)
                      ListTile(
                        leading: Icon(_destinations[i].icon),
                        title: Text(_destinations[i].title),
                        selected: i == _selected,
                        onTap: () => _select(i),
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
                builder: (context) => _destinations[_selected].build(),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _Destination {
  const _Destination({
    required this.title,
    required this.icon,
    required this.build,
  });

  final String title;
  final IconData icon;
  final Widget Function() build;
}
