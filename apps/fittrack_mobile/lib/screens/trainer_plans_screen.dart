import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/plan_item_toolbar.dart';
import '../widgets/rating_line.dart';
import 'plan_editor_page.dart';

/// The trainer's own plans: search, add, edit, publish and delete.
class TrainerPlansScreen extends StatefulWidget {
  const TrainerPlansScreen({
    super.key,
    required this.session,
    required this.plans,
    required this.exercises,
    required this.splitTypes,
    required this.muscleGroups,
  });

  final SessionController session;
  final PlanService plans;
  final ExerciseService exercises;
  final ReferenceDataService splitTypes;
  final ReferenceDataService muscleGroups;

  @override
  State<TrainerPlansScreen> createState() => _TrainerPlansScreenState();
}

class _TrainerPlansScreenState extends State<TrainerPlansScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);

  final _search = TextEditingController();
  final _items = <PlanListItem>[];
  Timer? _searchTimer;

  List<ReferenceOption>? _splitTypeOptions;
  List<ReferenceOption>? _muscleGroupOptions;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  int? _busyPlanId;
  String? _error;

  bool get _hasMore => _items.length < _totalCount;

  @override
  void initState() {
    super.initState();
    _load(reset: true);
  }

  @override
  void dispose() {
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  /// Loads a page of plans; the first load also loads the dropdown data, in
  /// parallel.
  Future<void> _load({bool reset = false}) async {
    final loadId = ++_loadCount;
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
      if (reset) {
        _items.clear();
        _page = 0;
        _totalCount = 0;
      }
    });
    try {
      final needsOptions =
          _splitTypeOptions == null || _muscleGroupOptions == null;
      final results = await Future.wait<Object>([
        widget.plans.list(
          page: page,
          pageSize: _pageSize,
          search: _search.text,
        ),
        if (needsOptions) widget.splitTypes.listAll(),
        if (needsOptions) widget.muscleGroups.listAll(),
      ]);
      if (!mounted || loadId != _loadCount) {
        return;
      }
      final result = results[0] as PagedResult<PlanListItem>;
      setState(() {
        if (needsOptions) {
          _splitTypeOptions = results[1] as List<ReferenceOption>;
          _muscleGroupOptions = results[2] as List<ReferenceOption>;
        }
        _items.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted && loadId == _loadCount) {
        setState(() => _isLoading = false);
      }
    }
  }

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, () => _load(reset: true));
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  bool get _isVerified =>
      widget.session.user?.trainerVerificationStatus ==
      TrainerVerificationStatuses.verified;

  String? get _verificationReason => _isVerified
      ? null
      : widget.session.user?.trainerVerificationStatus ==
            TrainerVerificationStatuses.rejected
      ? 'Verifikacija vašeg naloga je odbijena, pa ne možete kreirati planove.'
      : 'Planove možete kreirati nakon što administrator verifikuje vaš nalog.';

  String? get _newPlanDisabledReason {
    final verification = _verificationReason;
    if (verification != null) {
      return verification;
    }
    final splitTypes = _splitTypeOptions;
    if (splitTypes == null) {
      return _error ?? 'Učitavanje vrsta splitova je u toku.';
    }
    if (splitTypes.isEmpty) {
      return 'Administrator još nije dodao nijednu vrstu splita.';
    }
    return null;
  }

  Future<void> _openEditor([PlanListItem? plan]) async {
    final saved = await Navigator.of(context).push<PlanDraft>(
      MaterialPageRoute(
        builder: (_) => PlanEditorPage(
          plans: widget.plans,
          exercises: widget.exercises,
          splitTypes: _splitTypeOptions!,
          muscleGroups: _muscleGroupOptions!,
          planId: plan?.id,
        ),
      ),
    );
    if (saved == null || !mounted) {
      return;
    }
    // The list is newest first, so a cleared search shows a new plan on top.
    if (plan == null) {
      _search.clear();
    }
    _showMessage(
      plan == null
          ? 'Plan „${saved.name}” je kreiran.'
          : 'Plan „${saved.name}” je sačuvan.',
    );
    await _load(reset: true);
  }

  Future<void> _togglePublished(PlanListItem plan, bool publish) async {
    setState(() => _busyPlanId = plan.id);
    try {
      if (publish) {
        await widget.plans.publish(plan.id);
      } else {
        await widget.plans.unpublish(plan.id);
      }
      if (!mounted) {
        return;
      }
      final index = _items.indexWhere((item) => item.id == plan.id);
      if (index >= 0) {
        setState(() => _items[index] = plan.withPublished(publish));
      }
      _showMessage(
        publish
            ? 'Plan „${plan.name}” je objavljen i vidljiv klijentima.'
            : 'Plan „${plan.name}” je skinut s objave.',
      );
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _busyPlanId = null);
      }
    }
  }

  Future<void> _delete(PlanListItem plan) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Brisanje plana',
      message: 'Da li ste sigurni da želite obrisati plan „${plan.name}”?',
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _busyPlanId = plan.id);
    try {
      await widget.plans.delete(plan.id);
      if (!mounted) {
        return;
      }
      _showMessage('Plan „${plan.name}” je obrisan.');
      setState(() {
        _items.removeWhere((item) => item.id == plan.id);
        _totalCount -= 1;
      });
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _busyPlanId = null);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.session,
      builder: (context, _) {
        final reason = _newPlanDisabledReason;

        return Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              TextField(
                controller: _search,
                decoration: InputDecoration(
                  labelText: 'Pretraga po nazivu',
                  prefixIcon: const Icon(Icons.search),
                  suffixIcon: _search.text.isEmpty
                      ? null
                      : IconButton(
                          icon: const Icon(Icons.clear),
                          tooltip: 'Očisti pretragu',
                          onPressed: () {
                            _search.clear();
                            _onSearchChanged('');
                          },
                        ),
                ),
                onChanged: _onSearchChanged,
              ),
              const SizedBox(height: 12),
              PlanAddButton(
                label: 'Novi plan',
                disabledReason: reason,
                onPressed: _openEditor,
              ),
              const SizedBox(height: 12),
              Expanded(child: _buildBody(Theme.of(context))),
            ],
          ),
        );
      },
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                error,
                style: theme.textTheme.bodyMedium?.copyWith(
                  color: theme.colorScheme.error,
                ),
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 12),
              OutlinedButton(
                onPressed: () => _load(reset: true),
                child: const Text('Pokušaj ponovo'),
              ),
            ],
          ),
        );
      }
      if (_isLoading) {
        return const Center(child: CircularProgressIndicator());
      }
      return Center(
        child: Text(
          _search.text.trim().isEmpty
              ? 'Još nemate nijedan plan.'
              : 'Nijedan plan ne odgovara pretrazi.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return ListView.builder(
      itemCount: _items.length + 1,
      itemBuilder: (context, index) => index == _items.length
          ? _buildFooter(theme)
          : _buildRow(theme, _items[index]),
    );
  }

  Widget _buildRow(ThemeData theme, PlanListItem plan) {
    final isBusy = _busyPlanId == plan.id;
    final publishReason = isBusy
        ? 'Promjena je u toku.'
        : !plan.isPublished && !_isVerified
        ? _verificationReason
        : null;
    final deleteReason = isBusy
        ? 'Promjena je u toku.'
        : plan.isInUse
        ? 'Brisanje nije moguće: plan ima aktivne klijente '
              '(broj aktivnih kupovina: ${plan.activeClientCount}).'
        : null;

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: isBusy ? null : () => _openEditor(plan),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(plan.name, style: theme.textTheme.titleMedium),
              const SizedBox(height: 4),
              Text(
                '${plan.splitTypeName} · ${plan.durationWeeks} sedmica · '
                '${plan.workoutCount} treninga',
                style: theme.textTheme.bodyMedium,
              ),
              Text(
                'Cijena: ${PriceFormat.format(plan.price)}',
                style: theme.textTheme.bodyMedium,
              ),
              RatingLine(average: plan.averageRating, count: plan.reviewCount),
              if (plan.isInUse)
                Text(
                  'Aktivnih klijenata: ${plan.activeClientCount}',
                  style: theme.textTheme.bodySmall,
                ),
              const SizedBox(height: 8),
              Row(
                children: [
                  Tooltip(
                    message: publishReason ?? '',
                    child: Switch(
                      value: plan.isPublished,
                      onChanged: publishReason == null
                          ? (value) => _togglePublished(plan, value)
                          : null,
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Text(
                      plan.isPublished ? 'Objavljen' : 'Nije objavljen',
                      style: theme.textTheme.bodyMedium,
                    ),
                  ),
                  IconButton(
                    icon: const Icon(Icons.delete_outline),
                    tooltip: deleteReason ?? 'Obriši plan',
                    onPressed: deleteReason == null
                        ? () => _delete(plan)
                        : null,
                  ),
                ],
              ),
              if (deleteReason != null && !isBusy)
                Text(
                  deleteReason,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildFooter(ThemeData theme) {
    if (_isLoading) {
      return const Padding(
        padding: EdgeInsets.all(16),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    if (_error != null) {
      return Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          children: [
            Text(
              _error!,
              style: theme.textTheme.bodyMedium?.copyWith(
                color: theme.colorScheme.error,
              ),
              textAlign: TextAlign.center,
            ),
            TextButton(onPressed: _load, child: const Text('Pokušaj ponovo')),
          ],
        ),
      );
    }
    return _hasMore
        ? Padding(
            padding: const EdgeInsets.all(8),
            child: TextButton(
              onPressed: _load,
              child: const Text('Učitaj još'),
            ),
          )
        : const SizedBox(height: 16);
  }
}
