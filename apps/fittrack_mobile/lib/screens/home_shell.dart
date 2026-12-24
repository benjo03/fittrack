import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/active_workout_bar.dart';
import '../widgets/chat_icon_button.dart';
import '../workout/active_workout_controller.dart';
import 'account_screen.dart';
import 'chat_page.dart';
import 'client_home_screen.dart';
import 'client_plan_details_page.dart';
import 'client_plan_list_screen.dart';
import 'conversation_list_page.dart';
import 'my_plans_screen.dart';
import 'plan_catalog_screen.dart';
import 'profile_edit_page.dart';
import 'trainer_clients_screen.dart';
import 'trainer_home_screen.dart';
import 'trainer_plans_screen.dart';
import 'workout_details_page.dart';

/// The bottom navigation of a signed in trainer or client.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key, required this.session, required this.client});

  final SessionController session;
  final ApiClient client;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

enum _Tab { home, plans, requests, clients, catalog, myPlans, account }

class _HomeShellState extends State<HomeShell> {
  static const _titles = {
    _Tab.home: 'Početna',
    _Tab.plans: 'Planovi',
    _Tab.requests: 'Zahtjevi',
    _Tab.clients: 'Moji klijenti',
    _Tab.catalog: 'Planovi',
    _Tab.myPlans: 'Moji planovi',
    _Tab.account: 'Nalog',
  };
  static const _icons = {
    _Tab.home: (Icons.home_outlined, Icons.home),
    _Tab.plans: (Icons.list_alt_outlined, Icons.list_alt),
    _Tab.requests: (Icons.inbox_outlined, Icons.inbox),
    _Tab.clients: (Icons.group_outlined, Icons.group),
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
  late final _news = NewsService(widget.client);
  late final _profile = ProfileService(widget.client);
  late final _health = HealthService(widget.client);
  late final _recommendations = RecommendationService(widget.client);
  late final _progress = ProgressService(widget.client);
  late final _workouts = WorkoutService(widget.client);
  late final _trainerClients = TrainerClientService(widget.client);
  late final _planContent = ClientPlanContentStore(widget.client);
  late final _notifications = NotificationCenter(
    service: NotificationService(widget.client),
    link: SignalRNotificationLink(
      baseUrl: widget.client.baseUrl,
      token: () => widget.client.token,
    ),
  );
  late final _chatService = ChatService(widget.client);
  late final _chatLink = SignalRChatLink(
    baseUrl: widget.client.baseUrl,
    token: () => widget.client.token,
  );
  late final _chat = ChatCenter(
    service: _chatService,
    notifications: _notifications,
  );
  late final _splitTypes = ReferenceDataService(
    widget.client,
    ReferenceDataService.splitTypesPath,
  );
  late final _muscleGroups = ReferenceDataService(
    widget.client,
    ReferenceDataService.muscleGroupsPath,
  );
  late final _equipmentTypes = ReferenceDataService(
    widget.client,
    ReferenceDataService.equipmentTypesPath,
  );

  // Only a client logs workouts.
  ActiveWorkoutController? _activeWorkout;
  AppLifecycleListener? _lifecycle;

  @override
  void initState() {
    super.initState();
    if (widget.session.user?.role == AppRoles.client) {
      final activeWorkout = ActiveWorkoutController(_workouts);
      _activeWorkout = activeWorkout;
      _lifecycle = AppLifecycleListener(
        onShow: () => unawaited(activeWorkout.refresh()),
      );
      unawaited(activeWorkout.refresh());
      activeWorkout.recordsShown.addListener(_showHome);
    }
    _clientPlans.changed.addListener(_onPurchaseChanged);
    unawaited(_notifications.start());
    unawaited(_chat.start());
  }

  @override
  void dispose() {
    _lifecycle?.dispose();
    _activeWorkout?.dispose();
    _clientPlans.changed.removeListener(_onPurchaseChanged);
    _chat.dispose();
    unawaited(_chatLink.stop());
    _notifications.dispose();
    super.dispose();
  }

  // A cancelled purchase is no longer "Plaćeno" in the catalog: its screens
  // read their lists again, like after a payment.
  void _onPurchaseChanged() => _catalog.paymentsCompleted.value++;

  // Back and X on the finish screen end on Početna, the first tab.
  void _showHome() => setState(() => _index = 0);

  static List<_Tab> _tabsFor(String role) => [
    _Tab.home,
    if (role == AppRoles.trainer) ...[_Tab.plans, _Tab.requests, _Tab.clients],
    if (role == AppRoles.client) ...[_Tab.catalog, _Tab.myPlans],
    _Tab.account,
  ];

  // Opens what a notification is about: its tab first, so going back from the
  // item ends there, then the item itself on top of the notification list. A
  // purchase that is gone or not the user's gives a message and the list stays.
  Future<void> _openNotificationTarget(
    BuildContext context,
    AppNotification notification,
  ) async {
    final role = widget.session.user?.role;
    final destination = role == null
        ? null
        : NotificationDestinations.resolve(notification, role);
    if (role == null || destination == null) {
      return;
    }

    if (destination.screen == NotificationScreen.chat) {
      await _openChat(context, role, destination.targetId);
      return;
    }

    if (destination.screen == NotificationScreen.workoutDetails) {
      await _openWorkout(context, destination.targetId);
      return;
    }

    final tab = switch (destination.screen) {
      NotificationScreen.trainerHome => _Tab.home,
      NotificationScreen.trainerRequest => _Tab.requests,
      NotificationScreen.clientPlan => _Tab.myPlans,
      NotificationScreen.chat ||
      NotificationScreen.adminVerification ||
      NotificationScreen.workoutDetails => null,
    };
    final index = tab == null ? -1 : _tabsFor(role).indexOf(tab);
    if (index < 0) {
      return;
    }

    final id = destination.targetId;
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    if (id == null) {
      setState(() => _index = index);
      navigator.pop();
      return;
    }

    try {
      final details = await _clientPlans.details(id);
      if (!mounted) {
        return;
      }
      setState(() => _index = index);
      unawaited(
        navigator.push(
          MaterialPageRoute<void>(
            builder: (_) => ClientPlanDetailsPage(
              service: _clientPlans,
              id: id,
              title: details.item.planName,
              isTrainer: role == AppRoles.trainer,
            ),
          ),
        ),
      );
    } on ApiException catch (error) {
      _showTargetError(messenger, error);
    }
  }

  // A workout that is gone or not the user's gives a message and the
  // notification list stays.
  Future<void> _openWorkout(BuildContext context, int? id) async {
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    if (id == null) {
      setState(() => _index = 0);
      navigator.pop();
      return;
    }

    try {
      final workout = await _workouts.get(id);
      if (!mounted) {
        return;
      }
      setState(() => _index = 0);
      unawaited(
        navigator.push(
          MaterialPageRoute<void>(
            builder: (_) => WorkoutDetailsPage(
              service: _workouts,
              exercises: _exercises,
              id: id,
              title: workout.name,
            ),
          ),
        ),
      );
    } on ApiException catch (error) {
      _showTargetError(messenger, error);
    }
  }

  // A conversation that is gone or not the user's gives a message and the
  // notification list stays.
  Future<void> _openChat(BuildContext context, String role, int? id) async {
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    if (id == null) {
      unawaited(navigator.push(_conversationList(role)));
      return;
    }

    try {
      final conversation = await _chatService.conversation(id);
      if (!mounted) {
        return;
      }
      unawaited(
        navigator.push(
          MaterialPageRoute<void>(
            builder: (_) => ChatPage(
              conversation: conversation,
              role: role,
              service: _chatService,
              link: _chatLink,
              chatCenter: _chat,
              notifications: _notifications,
            ),
          ),
        ),
      );
    } on ApiException catch (error) {
      _showTargetError(messenger, error);
    }
  }

  // The user is read when the form opens, so it starts from the saved data.
  Future<void> _editProfile() async {
    final user = widget.session.user;
    if (user == null) {
      return;
    }
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => ProfileEditPage(
          session: widget.session,
          user: user,
          profile: _profile,
        ),
      ),
    );
  }

  Route<void> _conversationList(String role) => MaterialPageRoute<void>(
    builder: (_) => ConversationListPage(
      role: role,
      service: _chatService,
      link: _chatLink,
      chatCenter: _chat,
      notifications: _notifications,
    ),
  );

  void _showTargetError(ScaffoldMessengerState messenger, ApiException error) {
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

  @override
  Widget build(BuildContext context) {
    final user = widget.session.user;
    // Signing out clears the user just before this page is replaced.
    if (user == null) {
      return const SizedBox.shrink();
    }

    final tabs = _tabsFor(user.role);
    final tab = tabs[_index];
    final activeWorkout = _activeWorkout;

    return Scaffold(
      appBar: PageAppBar(
        title: _titles[tab]!,
        actions: [
          ChatIconButton(
            center: _chat,
            onPressed: () =>
                Navigator.of(context).push(_conversationList(user.role)),
          ),
          NotificationBell(
            center: _notifications,
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute<void>(
                builder: (_) => NotificationsPage(
                  center: _notifications,
                  onOpen: _openNotificationTarget,
                ),
              ),
            ),
          ),
        ],
      ),
      body: switch ((tab, user.role)) {
        (_Tab.home, AppRoles.trainer) => TrainerHomeScreen(
          session: widget.session,
          news: _news,
        ),
        (_Tab.home, _) => ClientHomeScreen(
          user: user,
          news: _news,
          activeWorkout: activeWorkout!,
          clientPlans: _clientPlans,
          personalPlans: _personalPlans,
          exercises: _exercises,
          muscleGroups: _muscleGroups,
          equipmentTypes: _equipmentTypes,
          health: _health,
          progress: _progress,
          recommendations: _recommendations,
          onEditProfile: _editProfile,
        ),
        (_Tab.plans, _) => TrainerPlansScreen(
          session: widget.session,
          plans: _plans,
          exercises: _exercises,
          splitTypes: _splitTypes,
          muscleGroups: _muscleGroups,
        ),
        (_Tab.clients, _) => TrainerClientsScreen(
          clients: _trainerClients,
          content: _planContent,
          exercises: _exercises,
          muscleGroups: _muscleGroups,
          changes: _chat,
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
        _ => AccountScreen(
          session: widget.session,
          user: user,
          profile: _profile,
        ),
      },
      bottomNavigationBar: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (activeWorkout != null)
            ActiveWorkoutBar(
              controller: activeWorkout,
              exercises: _exercises,
              muscleGroups: _muscleGroups,
              equipmentTypes: _equipmentTypes,
            ),
          NavigationBar(
            selectedIndex: _index,
            onDestinationSelected: (index) => setState(() => _index = index),
            destinations: [
              for (final item in tabs)
                NavigationDestination(
                  icon: Icon(_icons[item]!.$1),
                  selectedIcon: Icon(_icons[item]!.$2),
                  label: item == _Tab.clients ? 'Klijenti' : _titles[item]!,
                ),
            ],
          ),
        ],
      ),
    );
  }
}
