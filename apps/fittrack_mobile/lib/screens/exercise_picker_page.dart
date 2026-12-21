import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'custom_exercise_page.dart';

/// Search the exercise catalog and pick one. Closes with the chosen exercise.
class ExercisePickerPage extends StatefulWidget {
  const ExercisePickerPage({
    super.key,
    required this.service,
    required this.muscleGroups,
    this.equipmentTypes,
  });

  final ExerciseService service;
  final List<ReferenceOption> muscleGroups;

  /// When set, the page offers "Nova vlastita vježba" and closes with the
  /// exercise the user created.
  final List<ReferenceOption>? equipmentTypes;

  @override
  State<ExercisePickerPage> createState() => _ExercisePickerPageState();
}

class _ExercisePickerPageState extends State<ExercisePickerPage> {
  static const _pageSize = 20;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _thumbnailSize = 48.0;

  final _search = TextEditingController();
  final _items = <Exercise>[];
  Timer? _searchTimer;

  int? _muscleGroupId;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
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
      final result = await widget.service.list(
        page: page,
        pageSize: _pageSize,
        filter: ExerciseFilter(
          search: _search.text,
          muscleGroupId: _muscleGroupId,
        ),
      );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() {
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

  Future<void> _createCustom() async {
    final navigator = Navigator.of(context);
    final created = await navigator.push<Exercise>(
      MaterialPageRoute(
        builder: (_) => CustomExercisePage(
          service: widget.service,
          muscleGroups: widget.muscleGroups,
          equipmentTypes: widget.equipmentTypes!,
        ),
      ),
    );
    if (created != null && navigator.mounted) {
      navigator.pop(created);
    }
  }

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, () => _load(reset: true));
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      appBar: PageAppBar(
        title: 'Odabir vježbe',
        actions: [
          if (widget.equipmentTypes != null)
            IconButton(
              icon: const Icon(Icons.add),
              tooltip: 'Nova vlastita vježba',
              onPressed: _createCustom,
            ),
        ],
      ),
      body: SafeArea(
        child: Padding(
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
              DropdownButtonFormField<int?>(
                key: ValueKey(_muscleGroupId),
                initialValue: _muscleGroupId,
                isExpanded: true,
                decoration: const InputDecoration(labelText: 'Mišićna grupa'),
                items: [
                  const DropdownMenuItem<int?>(
                    value: null,
                    child: Text('Sve mišićne grupe'),
                  ),
                  for (final option in widget.muscleGroups)
                    DropdownMenuItem<int?>(
                      value: option.id,
                      child: Text(option.name),
                    ),
                ],
                onChanged: (value) {
                  _muscleGroupId = value;
                  _load(reset: true);
                },
              ),
              const SizedBox(height: 12),
              Expanded(child: _buildBody(theme)),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      if (_error != null) {
        return Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(
                _error!,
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
          'Nijedna vježba ne odgovara pretrazi.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return ListView.separated(
      itemCount: _items.length + 1,
      separatorBuilder: (_, _) => const Divider(height: 1),
      itemBuilder: (context, index) {
        if (index == _items.length) {
          return _buildFooter(theme);
        }
        final exercise = _items[index];
        return ListTile(
          leading: ExerciseImage(
            service: widget.service,
            imageUrl: exercise.imageUrl,
            size: _thumbnailSize,
          ),
          title: Text(exercise.name),
          subtitle: Text(
            '${exercise.muscleGroupName} · ${exercise.equipmentTypeName}',
          ),
          onTap: () => Navigator.of(context).pop(exercise),
        );
      },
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
    if (!_hasMore) {
      return const SizedBox(height: 16);
    }
    return Padding(
      padding: const EdgeInsets.all(8),
      child: TextButton(onPressed: _load, child: const Text('Učitaj još')),
    );
  }
}
