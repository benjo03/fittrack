import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'load_error_view.dart';

/// The "Rekordi" tab: the records per exercise, loaded page by page.
class RecordsTab extends StatefulWidget {
  const RecordsTab({super.key, required this.service, required this.exercises});

  final ProgressService service;
  final ExerciseService exercises;

  @override
  State<RecordsTab> createState() => _RecordsTabState();
}

class _RecordsTabState extends State<RecordsTab>
    with AutomaticKeepAliveClientMixin {
  static const _pageSize = 20;

  final _items = <ExerciseRecord>[];
  int _page = 0;
  int _totalCount = 0;
  bool _isLoading = false;
  String? _error;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final result = await widget.service.records(
        page: _page + 1,
        pageSize: _pageSize,
      );
      if (mounted) {
        setState(() {
          _items.addAll(result.items);
          _page++;
          _totalCount = result.totalCount;
        });
      }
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

  @override
  Widget build(BuildContext context) {
    super.build(context);
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: _load);
      }
      if (_isLoading) {
        return const Center(child: CircularProgressIndicator());
      }
      return const Center(
        child: Padding(
          padding: EdgeInsets.all(24),
          child: Text(
            'Još nemate rekorda. Završite trening.',
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    return ListView.builder(
      padding: const EdgeInsets.all(16),
      itemCount: _items.length + 1,
      itemBuilder: (context, index) =>
          index == _items.length ? _buildFooter() : _buildItem(_items[index]),
    );
  }

  Widget _buildItem(ExerciseRecord record) => Card(
    child: ListTile(
      leading: ExerciseImage(
        service: widget.exercises,
        imageUrl: record.imageUrl,
        size: 48,
      ),
      title: Text(record.exerciseName),
      subtitle: Text(
        '${record.muscleGroupName}\n'
        'Najveća težina: ${WorkoutFormat.weight(record.maxWeightKg)} kg\n'
        'Najviše ponavljanja: ${record.maxReps}\n'
        'Najbolja serija: ${WorkoutFormat.volume(record.bestSetVolumeKg)}',
      ),
    ),
  );

  Widget _buildFooter() {
    if (_isLoading) {
      return const Padding(
        padding: EdgeInsets.all(16),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    final error = _error;
    if (error != null) {
      return LoadErrorView(message: error, onRetry: _load);
    }
    return _items.length < _totalCount
        ? TextButton(onPressed: _load, child: const Text('Učitaj još'))
        : const SizedBox(height: 16);
  }
}
