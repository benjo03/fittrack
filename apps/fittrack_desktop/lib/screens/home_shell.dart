import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'client_plans_screen.dart';
import 'dashboard_screen.dart';
import 'exercises_screen.dart';
import 'news_screen.dart';
import 'reference_data_labels.dart';
import 'reference_data_screen.dart';
import 'reports_screen.dart';
import 'trainer_verifications_screen.dart';
import 'users_screen.dart';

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

  late final _muscleGroups = ReferenceDataService(
    widget.client,
    ReferenceDataLabels.muscleGroups.path,
  );
  late final _equipmentTypes = ReferenceDataService(
    widget.client,
    ReferenceDataLabels.equipmentTypes.path,
  );
  late final _splitTypes = ReferenceDataService(
    widget.client,
    ReferenceDataLabels.splitTypes.path,
  );

  // One service for all exercise screens, so loaded images are cached once.
  late final _exercises = ExerciseService(widget.client);

  late final _dashboard = DashboardService(widget.client);
  late final _news = NewsService(widget.client);
  late final _reports = ReportService(widget.client);
  late final _verifications = TrainerVerificationService(widget.client);
  late final _users = AdminUserService(widget.client);
  late final _clientPlans = ClientPlanService(widget.client);
  late final _notifications = NotificationCenter(
    service: NotificationService(widget.client),
    link: SignalRNotificationLink(
      baseUrl: widget.client.baseUrl,
      token: () => widget.client.token,
    ),
  );

  static const _verificationsIndex = 2;

  Widget _exercisesScreen({int? muscleGroupId, int? equipmentTypeId}) =>
      ExercisesScreen(
        service: _exercises,
        muscleGroups: _muscleGroups,
        equipmentTypes: _equipmentTypes,
        initialMuscleGroupId: muscleGroupId,
        initialEquipmentTypeId: equipmentTypeId,
      );

  late final List<_Destination> _destinations = [
    _Destination(
      title: 'Početna',
      icon: Icons.home_outlined,
      build: () => DashboardScreen(service: _dashboard),
    ),
    _Destination(
      title: 'Izvještaji',
      icon: Icons.picture_as_pdf_outlined,
      build: () => ReportsScreen(service: _reports, users: _users),
    ),
    _Destination(
      title: 'Verifikacija trenera',
      icon: Icons.verified_user_outlined,
      build: () => TrainerVerificationsScreen(service: _verifications),
    ),
    _Destination(
      title: 'Planovi klijenata',
      icon: Icons.assignment_outlined,
      build: () => ClientPlansScreen(service: _clientPlans),
    ),
    _Destination(
      title: 'Vijesti',
      icon: Icons.newspaper_outlined,
      build: () => NewsScreen(service: _news),
    ),
    _Destination(
      title: 'Korisnici',
      icon: Icons.people_outline,
      build: () => UsersScreen(
        service: _users,
        currentUsername: widget.session.user?.username ?? '',
      ),
    ),
    _Destination(
      title: 'Vježbe',
      icon: Icons.sports_gymnastics_outlined,
      build: _exercisesScreen,
    ),
    _Destination(
      title: ReferenceDataLabels.muscleGroups.title,
      icon: Icons.accessibility_new_outlined,
      build: () => ReferenceDataScreen(
        service: _muscleGroups,
        labels: ReferenceDataLabels.muscleGroups,
        usageScreenBuilder: (item) => _exercisesScreen(muscleGroupId: item.id),
      ),
    ),
    _Destination(
      title: ReferenceDataLabels.equipmentTypes.title,
      icon: Icons.fitness_center_outlined,
      build: () => ReferenceDataScreen(
        service: _equipmentTypes,
        labels: ReferenceDataLabels.equipmentTypes,
        usageScreenBuilder: (item) =>
            _exercisesScreen(equipmentTypeId: item.id),
      ),
    ),
    _Destination(
      title: ReferenceDataLabels.splitTypes.title,
      icon: Icons.view_week_outlined,
      build: () => ReferenceDataScreen(
        service: _splitTypes,
        labels: ReferenceDataLabels.splitTypes,
      ),
    ),
  ];

  @override
  void initState() {
    super.initState();
    unawaited(_notifications.start());
  }

  @override
  void dispose() {
    _notifications.dispose();
    super.dispose();
  }

  void _openNotifications() {
    _contentKey.currentState?.push(
      MaterialPageRoute<void>(
        builder: (_) => NotificationsPage(
          center: _notifications,
          onOpen: _openNotificationTarget,
        ),
      ),
    );
  }

  void _select(int index) {
    setState(() => _selected = index);
    _contentKey.currentState?.pushAndRemoveUntil(
      MaterialPageRoute<void>(builder: (_) => _destinations[index].build()),
      (_) => false,
    );
  }

  // Shows the request a notification is about. A request that no longer exists
  // gives a message on the notification list, which stays open.
  Future<void> _openNotificationTarget(
    BuildContext context,
    AppNotification notification,
  ) async {
    final destination = NotificationDestinations.resolve(
      notification,
      AppRoles.admin,
    );
    if (destination?.screen != NotificationScreen.adminVerification) {
      return;
    }

    final id = destination!.targetId;
    if (id == null) {
      _select(_verificationsIndex);
      return;
    }

    final messenger = ScaffoldMessenger.of(context);
    try {
      final request = await _verifications.details(id);
      if (!mounted) {
        return;
      }
      setState(() => _selected = _verificationsIndex);
      unawaited(
        _contentKey.currentState?.pushAndRemoveUntil(
          MaterialPageRoute<void>(
            builder: (_) => TrainerVerificationsScreen(
              service: _verifications,
              focus: request,
            ),
          ),
          (_) => false,
        ),
      );
    } on ApiException catch (error) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(
          SnackBar(
            content: Text(
              NotificationDestinations.isMissingTarget(error)
                  ? NotificationDestinations.missingTargetMessage
                  : error.message,
            ),
          ),
        );
    }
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
                    Row(
                      children: [
                        Expanded(
                          child: Text(
                            'FitTrack',
                            style: theme.textTheme.headlineSmall,
                          ),
                        ),
                        NotificationBell(
                          center: _notifications,
                          onPressed: _openNotifications,
                        ),
                      ],
                    ),
                    const SizedBox(height: 24),
                    Expanded(
                      child: ListView(
                        children: [
                          for (var i = 0; i < _destinations.length; i++)
                            ListTile(
                              leading: Icon(_destinations[i].icon),
                              title: Text(_destinations[i].title),
                              selected: i == _selected,
                              onTap: () => _select(i),
                            ),
                        ],
                      ),
                    ),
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
