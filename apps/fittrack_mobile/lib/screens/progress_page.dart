import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/records_list.dart';
import '../widgets/volume_chart.dart';
import '../widgets/weight_chart.dart';

/// The progress of a client in three tabs.
class ProgressPage extends StatelessWidget {
  const ProgressPage({
    super.key,
    required this.service,
    required this.exercises,
  });

  final ProgressService service;
  final ExerciseService exercises;

  @override
  Widget build(BuildContext context) => DefaultTabController(
    length: 3,
    child: Scaffold(
      appBar: const PageAppBar(title: 'Napredak'),
      body: Column(
        children: [
          const TabBar(
            tabs: [
              Tab(text: 'Težina'),
              Tab(text: 'Volumen'),
              Tab(text: 'Rekordi'),
            ],
          ),
          Expanded(
            child: TabBarView(
              children: [
                WeightTab(service: service),
                VolumeTab(service: service),
                RecordsTab(service: service, exercises: exercises),
              ],
            ),
          ),
        ],
      ),
    ),
  );
}
