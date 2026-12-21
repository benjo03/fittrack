import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';

/// The goal of a client: choosing a new one, with an optional target weight and
/// day, and the history of the earlier ones. A change never removes the old
/// goal; it stays in the history.
class GoalPage extends StatefulWidget {
  const GoalPage({super.key, required this.service});

  final HealthService service;

  @override
  State<GoalPage> createState() => _GoalPageState();
}

class _GoalPageState extends State<GoalPage> with ServerForm {
  static const _pageSize = 20;

  final _history = <Goal>[];
  final _weightKey = GlobalKey<FormFieldState<String>>();
  final _weight = TextEditingController();
  final _dateText = TextEditingController();
  Goal? _current;
  String? _selected;
  DateTime? _targetDate;
  double? _latestWeight;
  int _page = 0;
  int _totalCount = 0;
  bool _isLoading = false;
  String? _error;

  bool get _hasMore => _history.length < _totalCount;

  bool get _hasTarget =>
      _selected == GoalTypes.lose || _selected == GoalTypes.gain;

  double? get _typedWeight => HealthValidators.parseWeight(_weight.text);

  bool get _isCurrent {
    final current = _current;
    if (current == null || _selected != current.goalType) {
      return false;
    }
    return _hasTarget
        ? _typedWeight == current.targetWeightKg &&
              _targetDate == current.targetDate
        : true;
  }

  String? get _saveBlockedReason {
    if (isSending) {
      return 'Cilj se snima.';
    }
    if (_selected == null) {
      return 'Odaberite cilj.';
    }
    return _isCurrent ? 'Odabrani cilj je već postavljen.' : null;
  }

  static DateTime _today() {
    final now = DateTime.now();
    return DateTime(now.year, now.month, now.day);
  }

  @override
  void initState() {
    super.initState();
    _load(reset: true);
  }

  @override
  void dispose() {
    _weight.dispose();
    _dateText.dispose();
    super.dispose();
  }

  Future<void> _load({bool reset = false}) async {
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final results = await Future.wait<Object?>([
        widget.service.goalHistory(page: page, pageSize: _pageSize),
        if (reset) widget.service.currentGoal(),
        if (reset) widget.service.list(page: 1, pageSize: 1),
      ]);
      final result = results[0]! as PagedResult<Goal>;
      if (!mounted) {
        return;
      }
      setState(() {
        if (reset) {
          _history.clear();
          _current = results[1] as Goal?;
          final latest = (results[2]! as PagedResult<HealthLogEntry>).items;
          _latestWeight = latest.isEmpty ? null : latest.first.weightKg;
          _adopt(_current);
        }
        _history.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isLoading = false);
      }
    }
  }

  // The fields show the goal the server holds.
  void _adopt(Goal? goal) {
    _selected = goal?.goalType;
    _weight.text = goal?.targetWeightKg == null
        ? ''
        : WorkoutFormat.weight(goal!.targetWeightKg!);
    _targetDate = goal?.targetDate;
    _dateText.text = _targetDate == null ? '' : formatDate(_targetDate!);
  }

  void _select(String? goal) {
    setState(() {
      _selected = goal;
      if (!_hasTarget) {
        _weight.clear();
        _targetDate = null;
        _dateText.clear();
      }
    });
  }

  Future<void> _pickDate() async {
    final today = _today();
    final picked = await showDatePicker(
      context: context,
      initialDate: _targetDate ?? GoalValidators.earliest(today),
      firstDate: GoalValidators.earliest(today),
      lastDate: GoalValidators.latest(today),
      helpText: 'Ciljni datum',
    );
    if (picked == null || !mounted) {
      return;
    }
    _dateText.text = formatDate(picked);
    setState(() => _targetDate = picked);
    _weightKey.currentState?.validate();
  }

  void _clearDate() {
    _dateText.clear();
    setState(() => _targetDate = null);
    _weightKey.currentState?.validate();
  }

  Future<void> _save() =>
      submitForm({'goalType', 'targetWeightKg', 'targetDate'}, () async {
        final messenger = ScaffoldMessenger.of(context);
        final goal = _selected!;
        await widget.service.setGoal(
          goal,
          targetWeightKg: _hasTarget ? _typedWeight : null,
          targetDate: _hasTarget ? _targetDate : null,
        );
        messenger
          ..hideCurrentSnackBar()
          ..showSnackBar(
            SnackBar(
              content: Text('Cilj je promijenjen: ${GoalTypes.label(goal)}.'),
            ),
          );
        await _load(reset: true);
      });

  String _targetText(Goal goal) =>
      'Cilj: ${WorkoutFormat.weight(goal.targetWeightKg!)} kg do '
      '${formatDate(goal.targetDate!)}';

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final error = _error;
    final formError = this.formError;
    final latest = _latestWeight;

    return Scaffold(
      appBar: const PageAppBar(title: 'Cilj'),
      body: error != null && _history.isEmpty
          ? LoadErrorView(message: error, onRetry: () => _load(reset: true))
          : ListView(
              padding: const EdgeInsets.all(16),
              children: [
                Form(
                  key: formKey,
                  autovalidateMode: AutovalidateMode.onUserInteraction,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      DropdownButtonFormField<String>(
                        key: ValueKey('goal-$_selected'),
                        initialValue: _selected,
                        decoration: const InputDecoration(
                          labelText: 'Cilj',
                          helperText: 'Preporuka kalorija prati odabrani cilj.',
                        ),
                        items: [
                          for (final goal in GoalTypes.all)
                            DropdownMenuItem(
                              value: goal,
                              child: Text(GoalTypes.label(goal)),
                            ),
                        ],
                        onChanged: isSending ? null : _select,
                      ),
                      if (_hasTarget) ...[
                        const SizedBox(height: 16),
                        TextFormField(
                          key: _weightKey,
                          controller: _weight,
                          enabled: !isSending,
                          keyboardType: const TextInputType.numberWithOptions(
                            decimal: true,
                          ),
                          decoration: InputDecoration(
                            labelText: 'Ciljna težina (kg)',
                            helperText: latest == null
                                ? 'Neobavezno, zajedno s datumom. Od 20 do 500 kg.'
                                : 'Neobavezno, zajedno s datumom. '
                                      'Posljednja unesena težina: '
                                      '${WorkoutFormat.weight(latest)} kg.',
                            helperMaxLines: 3,
                            errorMaxLines: 3,
                          ),
                          onChanged: (_) => setState(() {}),
                          validator: (value) => GoalValidators.targetWeight(
                            value,
                            dateChosen: _targetDate != null,
                            goalType: _selected!,
                            latestWeightKg: latest,
                          ),
                          forceErrorText: serverError('targetWeightKg'),
                        ),
                        const SizedBox(height: 16),
                        TextFormField(
                          controller: _dateText,
                          readOnly: true,
                          enabled: !isSending,
                          onTap: _pickDate,
                          decoration: InputDecoration(
                            labelText: 'Ciljni datum',
                            helperText:
                                'Neobavezno, zajedno s težinom. Od 7 dana do '
                                '2 godine unaprijed.',
                            helperMaxLines: 3,
                            errorMaxLines: 3,
                            suffixIcon: _targetDate == null
                                ? const Icon(Icons.calendar_today)
                                : IconButton(
                                    tooltip: 'Ukloni datum',
                                    icon: const Icon(Icons.close),
                                    onPressed: isSending ? null : _clearDate,
                                  ),
                          ),
                          validator: (_) => GoalValidators.targetDate(
                            _targetDate,
                            _today(),
                            weightEntered: _weight.text.trim().isNotEmpty,
                          ),
                          forceErrorText: serverError('targetDate'),
                        ),
                      ],
                      const SizedBox(height: 16),
                      DisabledWithReasonButton(
                        onPressed: _save,
                        disabledReason: _saveBlockedReason,
                        child: isSending
                            ? const SizedBox.square(
                                dimension: 20,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2,
                                ),
                              )
                            : const Text('Sačuvaj cilj'),
                      ),
                      if (formError != null)
                        Padding(
                          padding: const EdgeInsets.only(top: 8),
                          child: Text(
                            formError,
                            style: theme.textTheme.bodyMedium?.copyWith(
                              color: theme.colorScheme.error,
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
                const SizedBox(height: 24),
                Text('Historija ciljeva', style: theme.textTheme.titleMedium),
                const SizedBox(height: 8),
                if (_history.isEmpty && !_isLoading)
                  const Text('Još niste odabrali cilj.'),
                for (final goal in _history)
                  Card(
                    child: ListTile(
                      title: Text(GoalTypes.label(goal.goalType)),
                      subtitle: Text(
                        [
                          'Od ${formatDateTime(goal.createdAt)}',
                          if (goal.targetWeightKg != null &&
                              goal.targetDate != null)
                            _targetText(goal),
                        ].join('\n'),
                      ),
                      isThreeLine: goal.targetWeightKg != null,
                      trailing: goal.isCurrent
                          ? const Chip(label: Text('Trenutni'))
                          : null,
                    ),
                  ),
                if (_isLoading)
                  const Padding(
                    padding: EdgeInsets.all(16),
                    child: Center(child: CircularProgressIndicator()),
                  ),
                if (error != null)
                  Text(
                    error,
                    style: theme.textTheme.bodyMedium?.copyWith(
                      color: theme.colorScheme.error,
                    ),
                  ),
                if (_hasMore && !_isLoading)
                  TextButton(onPressed: _load, child: const Text('Učitaj još')),
              ],
            ),
    );
  }
}
