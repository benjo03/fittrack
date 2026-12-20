import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'client_plan_list_screen.dart';
import 'personal_plans_screen.dart';

/// "Moji planovi" of a client: the plans bought from trainers ("Kupljeni") and
/// the ones the client built ("Vlastiti").
class MyPlansScreen extends StatelessWidget {
  const MyPlansScreen({
    super.key,
    required this.clientPlans,
    required this.personalPlans,
    required this.exercises,
    required this.splitTypes,
    required this.muscleGroups,
  });

  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;
  final ExerciseService exercises;
  final ReferenceDataService splitTypes;
  final ReferenceDataService muscleGroups;

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 2,
      child: Column(
        children: [
          const TabBar(
            tabs: [
              Tab(text: 'Kupljeni'),
              Tab(text: 'Vlastiti'),
            ],
          ),
          Expanded(
            child: TabBarView(
              children: [
                ClientPlanListScreen(
                  service: clientPlans,
                  mode: ClientPlanListMode.client,
                ),
                PersonalPlansScreen(
                  plans: personalPlans,
                  exercises: exercises,
                  splitTypes: splitTypes,
                  muscleGroups: muscleGroups,
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
