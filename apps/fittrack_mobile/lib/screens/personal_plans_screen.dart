import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/plan_item_toolbar.dart';
import 'plan_editor_page.dart';

/// The client's own plans: search, add, edit and delete. They are never sold,
/// never published and no trainer sees them.
class PersonalPlansScreen extends StatefulWidget {
  const PersonalPlansScreen({
    super.key,
    required this.plans,
    required this.exercises,
    required this.splitTypes,
    required this.muscleGroups,
  });

  final PersonalPlanService plans;
  final ExerciseService exercises;
  final ReferenceDataService splitTypes;
  final ReferenceDataService muscleGroups;

  @override
  State<PersonalPlansScreen> createState() => _PersonalPlansScreenState();
}

class _PersonalPlansScreenState extends State<PersonalPlansScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _busyReason = 'Promjena je u toku.';

  final _search = TextEditingController();
  final _items = <PersonalPlanListItem>[];
  Timer? _searchTimer;

  List<ReferenceOption>? _splitTypeOptions;
  List<ReferenceOption>? _muscleGroupOptions;

  /// How many own plans the client has. Known only from a list that is not
  /// searched, and then kept up to date by adding and deleting.
  int? _ownCount;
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
      final result = results[0] as PagedResult<PersonalPlanListItem>;
      setState(() {
        if (needsOptions) {
          _splitTypeOptions = results[1] as List<ReferenceOption>;
          _muscleGroupOptions = results[2] as List<ReferenceOption>;
        }
        _items.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
        if (_search.text.trim().isEmpty) {
          _ownCount = result.totalCount;
        }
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

  String? get _newPlanDisabledReason {
    final splitTypes = _splitTypeOptions;
    if (splitTypes == null) {
      return _error ?? 'Učitavanje vrsta splitova je u toku.';
    }
    if (splitTypes.isEmpty) {
      return 'Administrator još nije dodao nijednu vrstu splita.';
    }
    final count = _ownCount;
    if (count != null && count >= PlanLimits.maxPersonalPlans) {
      return 'Imate ${PlanLimits.maxPersonalPlans} vlastitih planova, što je '
          'najviše. Obrišite jedan da biste dodali novi.';
    }
    return null;
  }

  Future<void> _openEditor([PersonalPlanListItem? plan]) async {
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
          ? 'Vlastiti plan „${saved.name}” je kreiran.'
          : 'Vlastiti plan „${saved.name}” je sačuvan.',
    );
    await _load(reset: true);
  }

  Future<void> _delete(PersonalPlanListItem plan) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Brisanje vlastitog plana',
      message:
          'Da li ste sigurni da želite obrisati vlastiti plan „${plan.name}”? '
          'Plan se ne može obnoviti. Ako je neki njegov trening u toku, '
          'brisanje nije moguće dok ga ne završite ili odbacite.',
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
      _showMessage('Vlastiti plan „${plan.name}” je obrisan.');
      setState(() {
        _items.removeWhere((item) => item.id == plan.id);
        _totalCount -= 1;
        _ownCount = _ownCount == null ? null : _ownCount! - 1;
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
            disabledReason: _newPlanDisabledReason,
            onPressed: _openEditor,
          ),
          const SizedBox(height: 12),
          Expanded(child: _buildBody(Theme.of(context))),
        ],
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: () => _load(reset: true));
      }
      if (_isLoading) {
        return const Center(child: CircularProgressIndicator());
      }
      return Center(
        child: Text(
          _search.text.trim().isEmpty
              ? 'Još nemate nijedan vlastiti plan.'
              : 'Nijedan vlastiti plan ne odgovara pretrazi.',
          style: theme.textTheme.bodyLarge,
          textAlign: TextAlign.center,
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

  Widget _buildRow(ThemeData theme, PersonalPlanListItem plan) {
    final isBusy = _busyPlanId == plan.id;

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: InkWell(
        borderRadius: BorderRadius.circular(12),
        onTap: isBusy ? null : () => _openEditor(plan),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(plan.name, style: theme.textTheme.titleMedium),
                    const SizedBox(height: 4),
                    Text(
                      '${plan.splitTypeName} · ${plan.workoutCount} treninga',
                      style: theme.textTheme.bodyMedium,
                    ),
                    Text(
                      'Kreiran: ${formatDate(plan.createdAt.toLocal())}',
                      style: theme.textTheme.bodySmall,
                    ),
                  ],
                ),
              ),
              IconButton(
                icon: const Icon(Icons.delete_outline),
                tooltip: isBusy ? _busyReason : 'Obriši plan',
                onPressed: isBusy ? null : () => _delete(plan),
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
    final error = _error;
    if (error != null) {
      return Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          children: [
            Text(
              error,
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
