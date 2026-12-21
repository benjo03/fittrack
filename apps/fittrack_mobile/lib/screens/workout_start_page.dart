import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';

/// Where a workout can start from: nothing (empty), a workout of a bought
/// Confirmed plan or a workout of an own plan. The page closes with the
/// started [Workout].
class WorkoutStartPage extends StatefulWidget {
  const WorkoutStartPage({
    super.key,
    required this.service,
    required this.clientPlans,
    required this.personalPlans,
  });

  final WorkoutService service;
  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;

  @override
  State<WorkoutStartPage> createState() => _WorkoutStartPageState();
}

/// A choice inside a plan: its name and how many exercises it has.
class _Choice {
  const _Choice(this.id, this.name, this.exerciseCount);

  final int id;
  final String name;
  final int exerciseCount;
}

class _WorkoutStartPageState extends State<WorkoutStartPage> {
  static const _pageSize = 50;
  static const _startingReason = 'Trening se pokreće.';

  List<ClientPlanListItem>? _bought;
  List<PersonalPlanListItem>? _own;
  final _boughtChoices = <int, List<_Choice>>{};
  final _ownChoices = <int, List<_Choice>>{};
  final _choiceErrors = <String, String>{};
  String? _error;
  bool _isStarting = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final results = await Future.wait([
        widget.clientPlans.listMine(
          page: 1,
          pageSize: _pageSize,
          status: ClientPlanStatuses.confirmed,
        ),
        widget.personalPlans.list(page: 1, pageSize: _pageSize),
      ]);
      if (!mounted) {
        return;
      }
      setState(() {
        _bought = (results[0] as PagedResult<ClientPlanListItem>).items;
        _own = (results[1] as PagedResult<PersonalPlanListItem>).items;
      });
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  Future<void> _loadBoughtChoices(int planId) async {
    if (_boughtChoices.containsKey(planId)) {
      return;
    }
    try {
      final details = await widget.clientPlans.details(planId);
      if (mounted) {
        setState(() {
          _choiceErrors.remove('b$planId');
          _boughtChoices[planId] = [
            for (final workout in details.workouts)
              _Choice(workout.id, workout.name, workout.exerciseCount),
          ];
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _choiceErrors['b$planId'] = error.message);
      }
    }
  }

  Future<void> _loadOwnChoices(int planId) async {
    if (_ownChoices.containsKey(planId)) {
      return;
    }
    try {
      final plan = await widget.personalPlans.get(planId);
      if (mounted) {
        setState(() {
          _choiceErrors.remove('o$planId');
          _ownChoices[planId] = [
            for (final workout in plan.workouts)
              _Choice(workout.id!, workout.name, workout.exercises.length),
          ];
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _choiceErrors['o$planId'] = error.message);
      }
    }
  }

  Future<void> _start({int? planWorkoutId}) async {
    if (_isStarting) {
      return;
    }
    setState(() => _isStarting = true);
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    try {
      final workout = await widget.service.start(planWorkoutId: planWorkoutId);
      if (navigator.mounted) {
        navigator.pop(workout);
      }
    } on ApiException catch (error) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(error.message)));
      if (mounted) {
        setState(() => _isStarting = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: PageAppBar(
        title: 'Novi trening',
        blockedReason: _isStarting ? _startingReason : null,
      ),
      body: SafeArea(child: _buildBody(context)),
    );
  }

  Widget _buildBody(BuildContext context) {
    if (_error != null) {
      return LoadErrorView(message: _error!, onRetry: _load);
    }
    final bought = _bought;
    final own = _own;
    if (bought == null || own == null) {
      return const Center(child: CircularProgressIndicator());
    }

    final theme = Theme.of(context);
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        FilledButton.icon(
          onPressed: _isStarting ? null : () => _start(),
          icon: const Icon(Icons.play_arrow),
          label: Text(_isStarting ? 'Pokretanje...' : 'Prazan trening'),
        ),
        const SizedBox(height: 24),
        Text('Kupljeni planovi', style: theme.textTheme.titleMedium),
        if (bought.isEmpty)
          const _EmptyText(
            'Nemate potvrđen plan od trenera. Trening iz kupljenog plana '
            'možete započeti tek kad trener potvrdi vaš zahtjev.',
          ),
        for (final plan in bought)
          _planTile(
            title: plan.planName,
            subtitle: plan.trainerName,
            choices: _boughtChoices[plan.id],
            error: _choiceErrors['b${plan.id}'],
            onExpand: () => _loadBoughtChoices(plan.id),
          ),
        const SizedBox(height: 24),
        Text('Vlastiti planovi', style: theme.textTheme.titleMedium),
        if (own.isEmpty)
          const _EmptyText(
            'Nemate vlastiti plan. Napravite ga u "Moji planovi", na kartici '
            '"Vlastiti".',
          ),
        for (final plan in own)
          _planTile(
            title: plan.name,
            subtitle: plan.splitTypeName,
            choices: _ownChoices[plan.id],
            error: _choiceErrors['o${plan.id}'],
            onExpand: () => _loadOwnChoices(plan.id),
          ),
      ],
    );
  }

  Widget _planTile({
    required String title,
    required String subtitle,
    required List<_Choice>? choices,
    required String? error,
    required VoidCallback onExpand,
  }) {
    return Card(
      child: ExpansionTile(
        title: Text(title),
        subtitle: Text(subtitle),
        onExpansionChanged: (isOpen) {
          if (isOpen) {
            onExpand();
          }
        },
        children: [
          if (error != null)
            ListTile(
              title: Text(error),
              trailing: TextButton(
                onPressed: onExpand,
                child: const Text('Pokušaj ponovo'),
              ),
            )
          else if (choices == null)
            const Padding(
              padding: EdgeInsets.all(16),
              child: Center(child: CircularProgressIndicator()),
            )
          else
            for (final choice in choices)
              ListTile(
                title: Text(choice.name),
                subtitle: Text('Broj vježbi: ${choice.exerciseCount}'),
                trailing: const Icon(Icons.play_arrow),
                enabled: !_isStarting,
                onTap: () => _start(planWorkoutId: choice.id),
              ),
        ],
      ),
    );
  }
}

class _EmptyText extends StatelessWidget {
  const _EmptyText(this.message);

  final String message;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Text(message, style: Theme.of(context).textTheme.bodyMedium),
    );
  }
}
