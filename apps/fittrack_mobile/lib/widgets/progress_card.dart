import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../screens/progress_page.dart';

/// The "Napredak" card of a client's Početna: the way to the progress charts.
class ProgressCard extends StatelessWidget {
  const ProgressCard({
    super.key,
    required this.service,
    required this.exercises,
  });

  final ProgressService service;
  final ExerciseService exercises;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('Napredak', style: theme.textTheme.titleMedium),
            const SizedBox(height: 8),
            const Text('Težina, volumen po mišićnim grupama i lični rekordi.'),
            const SizedBox(height: 8),
            FilledButton.icon(
              onPressed: () => Navigator.of(context).push<void>(
                MaterialPageRoute(
                  builder: (_) =>
                      ProgressPage(service: service, exercises: exercises),
                ),
              ),
              icon: const Icon(Icons.show_chart),
              label: const Text('Pogledaj napredak'),
            ),
          ],
        ),
      ),
    );
  }
}
