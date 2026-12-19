import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'exercise_form_page.dart';
import 'image_picker.dart';

/// Search, filter, add, edit and delete exercises.
class ExercisesScreen extends StatefulWidget {
  const ExercisesScreen({
    super.key,
    required this.service,
    required this.muscleGroups,
    required this.equipmentTypes,
    this.pickImage = pickImageFile,
    this.initialMuscleGroupId,
    this.initialEquipmentTypeId,
  });

  final ExerciseService service;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;
  final ImagePicker pickImage;

  /// A filter that is already set when the screen opens, for example from the
  /// usage count of a muscle group.
  final int? initialMuscleGroupId;
  final int? initialEquipmentTypeId;

  @override
  State<ExercisesScreen> createState() => _ExercisesScreenState();
}

class _ExercisesScreenState extends State<ExercisesScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _thumbnailSize = 48.0;

  final _search = TextEditingController();
  Timer? _searchTimer;

  PagedResult<Exercise>? _result;
  List<ReferenceOption>? _muscleGroupOptions;
  List<ReferenceOption>? _equipmentOptions;
  String? _error;
  bool _isLoading = true;
  bool _isDeleting = false;
  int _page = 1;
  int _loadCount = 0;
  int? _muscleGroupId;
  int? _equipmentTypeId;

  @override
  void initState() {
    super.initState();
    _muscleGroupId = widget.initialMuscleGroupId;
    _equipmentTypeId = widget.initialEquipmentTypeId;
    _loadOptions();
    _load();
  }

  @override
  void dispose() {
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  Future<void> _loadOptions() async {
    try {
      final options = await Future.wait([
        widget.muscleGroups.listAll(),
        widget.equipmentTypes.listAll(),
      ]);
      if (mounted) {
        setState(() {
          _muscleGroupOptions = options[0];
          _equipmentOptions = options[1];
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  ExerciseFilter get _filter => ExerciseFilter(
    search: _search.text,
    muscleGroupId: _muscleGroupId,
    equipmentTypeId: _equipmentTypeId,
  );

  Future<void> _load() async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      var result = await widget.service.list(
        page: _page,
        pageSize: _pageSize,
        filter: _filter,
      );
      // The last exercise of the last page was deleted.
      if (result.items.isEmpty && _page > 1) {
        _page = result.totalPages < 1 ? 1 : result.totalPages;
        result = await widget.service.list(
          page: _page,
          pageSize: _pageSize,
          filter: _filter,
        );
      }
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() => _result = result);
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
    _searchTimer = Timer(_searchDelay, _restartFromFirstPage);
  }

  void _restartFromFirstPage() {
    _page = 1;
    _load();
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  String? get _addDisabledReason {
    final muscleGroups = _muscleGroupOptions;
    final equipment = _equipmentOptions;
    if (muscleGroups == null || equipment == null) {
      return _error ?? 'Učitavanje mišićnih grupa i opreme je u toku.';
    }
    if (muscleGroups.isEmpty) {
      return 'Prvo dodajte barem jednu mišićnu grupu.';
    }
    if (equipment.isEmpty) {
      return 'Prvo dodajte barem jednu vrstu opreme.';
    }
    return null;
  }

  Future<void> _openForm([Exercise? exercise]) async {
    final saved = await Navigator.of(context).push<Exercise>(
      MaterialPageRoute(
        builder: (_) => ExerciseFormPage(
          service: widget.service,
          muscleGroups: _muscleGroupOptions!,
          equipmentTypes: _equipmentOptions!,
          pickImage: widget.pickImage,
          exercise: exercise,
        ),
      ),
    );
    if (!mounted) {
      return;
    }

    if (saved != null) {
      if (exercise == null) {
        // The list is newest first, so cleared filters and the first page show the new exercise on top.
        _search.clear();
        _muscleGroupId = null;
        _equipmentTypeId = null;
        _page = 1;
      }
      _showMessage(
        exercise == null
            ? 'Vježba „${saved.name}” je dodana.'
            : 'Vježba „${saved.name}” je izmijenjena.',
      );
    }
    // Also after closing without saving: a failed image upload can leave a saved exercise behind.
    await _load();
  }

  Future<void> _delete(Exercise exercise) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Brisanje vježbe',
      message:
          'Da li ste sigurni da želite obrisati vježbu „${exercise.name}”?',
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isDeleting = true);
    try {
      await widget.service.delete(exercise.id);
      if (!mounted) {
        return;
      }
      _showMessage('Vježba „${exercise.name}” je obrisana.');
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
        await _load();
      }
    } finally {
      if (mounted) {
        setState(() => _isDeleting = false);
      }
    }
  }

  void _goToPage(int page) {
    _page = page;
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final addReason = _addDisabledReason;

    return Scaffold(
      appBar: const PageAppBar(title: 'Vježbe'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Wrap(
              spacing: 16,
              runSpacing: 12,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                SizedBox(
                  width: 280,
                  child: TextField(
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
                ),
                if (_muscleGroupOptions != null)
                  _buildFilter(
                    label: 'Mišićna grupa',
                    allLabel: 'Sve mišićne grupe',
                    options: _muscleGroupOptions!,
                    selected: _muscleGroupId,
                    onChanged: (value) {
                      _muscleGroupId = value;
                      _restartFromFirstPage();
                    },
                  ),
                if (_equipmentOptions != null)
                  _buildFilter(
                    label: 'Oprema',
                    allLabel: 'Sva oprema',
                    options: _equipmentOptions!,
                    selected: _equipmentTypeId,
                    onChanged: (value) {
                      _equipmentTypeId = value;
                      _restartFromFirstPage();
                    },
                  ),
                Tooltip(
                  message: addReason ?? '',
                  child: FilledButton.icon(
                    onPressed: addReason == null ? () => _openForm() : null,
                    icon: const Icon(Icons.add),
                    label: const Text('Dodaj vježbu'),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),
            Expanded(child: _buildBody(Theme.of(context))),
            _buildPager(),
          ],
        ),
      ),
    );
  }

  Widget _buildFilter({
    required String label,
    required String allLabel,
    required List<ReferenceOption> options,
    required int? selected,
    required ValueChanged<int?> onChanged,
  }) => SizedBox(
    width: 220,
    child: DropdownButtonFormField<int?>(
      key: ValueKey('$label-$selected'),
      initialValue: selected,
      isExpanded: true,
      decoration: InputDecoration(labelText: label),
      items: [
        DropdownMenuItem<int?>(value: null, child: Text(allLabel)),
        for (final option in options)
          DropdownMenuItem<int?>(value: option.id, child: Text(option.name)),
      ],
      onChanged: onChanged,
    ),
  );

  Widget _buildBody(ThemeData theme) {
    final result = _result;
    final error = _error;

    if (error != null && result == null) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(error, style: TextStyle(color: theme.colorScheme.error)),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: () {
                _loadOptions();
                _load();
              },
              child: const Text('Pokušaj ponovo'),
            ),
          ],
        ),
      );
    }
    if (result == null) {
      return const Center(child: CircularProgressIndicator());
    }
    if (result.items.isEmpty) {
      final isFiltered =
          _search.text.trim().isNotEmpty ||
          _muscleGroupId != null ||
          _equipmentTypeId != null;
      return Center(
        child: Text(
          isFiltered
              ? 'Nijedna vježba ne odgovara pretrazi.'
              : 'Nema unesenih vježbi.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return Column(
      children: [
        if (_isLoading) const LinearProgressIndicator(),
        Expanded(
          child: ListView.separated(
            itemCount: result.items.length,
            separatorBuilder: (_, _) => const Divider(height: 1),
            itemBuilder: (_, index) => _buildRow(result.items[index]),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(Exercise exercise) {
    final deleteReason = !exercise.canEdit
        ? 'Ovu vježbu ne možete obrisati.'
        : exercise.isInUse
        ? 'Brisanje nije moguće: vježba se koristi u planovima '
              '(broj planova: ${exercise.planUsageCount}).'
        : _isDeleting
        ? 'Brisanje je u toku.'
        : null;
    final editReason = exercise.canEdit
        ? null
        : 'Ovu vježbu ne možete mijenjati.';

    return ListTile(
      key: ValueKey('exercise-${exercise.id}'),
      leading: ExerciseImage(
        service: widget.service,
        imageUrl: exercise.imageUrl,
        size: _thumbnailSize,
      ),
      title: Text(exercise.name),
      subtitle: Text(
        '${exercise.muscleGroupName} · ${exercise.equipmentTypeName}'
        '${exercise.isCustom ? ' · Vlastita vježba' : ''}',
      ),
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          IconButton(
            icon: const Icon(Icons.edit_outlined),
            tooltip: editReason ?? 'Izmijeni',
            onPressed: editReason == null ? () => _openForm(exercise) : null,
          ),
          IconButton(
            icon: const Icon(Icons.delete_outline),
            tooltip: deleteReason ?? 'Obriši',
            onPressed: deleteReason == null ? () => _delete(exercise) : null,
          ),
        ],
      ),
    );
  }

  Widget _buildPager() {
    final result = _result;
    if (result == null || result.totalPages <= 1) {
      return const SizedBox(height: 8);
    }

    return Padding(
      padding: const EdgeInsets.only(top: 8),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          IconButton(
            icon: const Icon(Icons.chevron_left),
            tooltip: _page > 1 ? 'Prethodna stranica' : 'Ovo je prva stranica.',
            onPressed: _page > 1 && !_isLoading
                ? () => _goToPage(_page - 1)
                : null,
          ),
          Text('Stranica $_page od ${result.totalPages}'),
          IconButton(
            icon: const Icon(Icons.chevron_right),
            tooltip: _page < result.totalPages
                ? 'Sljedeća stranica'
                : 'Ovo je posljednja stranica.',
            onPressed: _page < result.totalPages && !_isLoading
                ? () => _goToPage(_page + 1)
                : null,
          ),
        ],
      ),
    );
  }
}
