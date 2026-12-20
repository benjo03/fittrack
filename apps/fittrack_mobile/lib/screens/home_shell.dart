import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'account_screen.dart';
import 'client_home_screen.dart';
import 'client_plan_list_screen.dart';
import 'my_plans_screen.dart';
import 'plan_catalog_screen.dart';
import 'trainer_home_screen.dart';
import 'trainer_plans_screen.dart';

/// The bottom navigation of a signed in trainer or client.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key, required this.session, required this.client});

  final SessionController session;
  final ApiClient client;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

enum _Tab { home, plans, requests, catalog, myPlans, account }

class _HomeShellState extends State<HomeShell> {
  static const _titles = {
    _Tab.home: 'Početna',
    _Tab.plans: 'Planovi',
    _Tab.requests: 'Zahtjevi',
    _Tab.catalog: 'Planovi',
    _Tab.myPlans: 'Moji planovi',
    _Tab.account: 'Nalog',
  };
  static const _icons = {
    _Tab.home: (Icons.home_outlined, Icons.home),
    _Tab.plans: (Icons.list_alt_outlined, Icons.list_alt),
    _Tab.requests: (Icons.inbox_outlined, Icons.inbox),
    _Tab.catalog: (Icons.storefront_outlined, Icons.storefront),
    _Tab.myPlans: (Icons.assignment_outlined, Icons.assignment),
    _Tab.account: (Icons.person_outline, Icons.person),
  };

  int _index = 0;

  // One service for all plan screens, so loaded exercise images are cached once.
  late final _plans = PlanService(widget.client);
  late final _catalog = PlanCatalogService(widget.client);
  late final _clientPlans = ClientPlanService(widget.client);
  late final _personalPlans = PersonalPlanService(widget.client);
  late final _exercises = ExerciseService(widget.client);
  late final _notifications = NotificationCenter(
    service: NotificationService(widget.client),
    link: SignalRNotificationLink(
      baseUrl: widget.client.baseUrl,
      token: () => widget.client.token,
    ),
  );
  late final _splitTypes = ReferenceDataService(
    widget.client,
    ReferenceDataService.splitTypesPath,
  );
  late final _muscleGroups = ReferenceDataService(
    widget.client,
    ReferenceDataService.muscleGroupsPath,
  );

  @override
  void initState() {
    super.initState();
    _clientPlans.changed.addListener(_onPurchaseChanged);
    unawaited(_notifications.start());
  }

  @override
  void dispose() {
    _clientPlans.changed.removeListener(_onPurchaseChanged);
    _notifications.dispose();
    super.dispose();
  }

  // A cancelled purchase is no longer "Plaćeno" in the catalog: its screens
  // read their lists again, like after a payment.
  void _onPurchaseChanged() => _catalog.paymentsCompleted.value++;

  @override
  Widget build(BuildContext context) {
    final user = widget.session.user;
    // Signing out clears the user just before this page is replaced.
    if (user == null) {
      return const SizedBox.shrink();
    }

    final tabs = [
      _Tab.home,
      if (user.role == AppRoles.trainer) ...[_Tab.plans, _Tab.requests],
      if (user.role == AppRoles.client) ...[_Tab.catalog, _Tab.myPlans],
      _Tab.account,
    ];
    final tab = tabs[_index];

    return Scaffold(
      appBar: PageAppBar(
        title: _titles[tab]!,
        actions: [
          NotificationBell(
            center: _notifications,
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute<void>(
                builder: (_) => NotificationsPage(center: _notifications),
              ),
            ),
          ),
        ],
      ),
      body: switch ((tab, user.role)) {
        (_Tab.home, AppRoles.trainer) => TrainerHomeScreen(
          session: widget.session,
        ),
        (_Tab.home, _) => ClientHomeScreen(user: user),
        (_Tab.plans, _) => TrainerPlansScreen(
          session: widget.session,
          plans: _plans,
          exercises: _exercises,
          splitTypes: _splitTypes,
          muscleGroups: _muscleGroups,
        ),
        (_Tab.requests, _) => ClientPlanListScreen(
          service: _clientPlans,
          mode: ClientPlanListMode.trainer,
        ),
        (_Tab.myPlans, _) => MyPlansScreen(
          clientPlans: _clientPlans,
          personalPlans: _personalPlans,
          exercises: _exercises,
          splitTypes: _splitTypes,
          muscleGroups: _muscleGroups,
        ),
        (_Tab.catalog, _) => PlanCatalogScreen(
          catalog: _catalog,
          exercises: _exercises,
          splitTypes: _splitTypes,
        ),
        _ => AccountScreen(session: widget.session, user: user),
      },
      bottomNavigationBar: NavigationBar(
        selectedIndex: _index,
        onDestinationSelected: (index) => setState(() => _index = index),
        destinations: [
          for (final item in tabs)
            NavigationDestination(
              icon: Icon(_icons[item]!.$1),
              selectedIcon: Icon(_icons[item]!.$2),
              label: _titles[item]!,
            ),
        ],
      ),
    );
  }
}
