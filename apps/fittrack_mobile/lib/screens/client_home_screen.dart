import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/health_card.dart';
import '../widgets/latest_news_section.dart';
import '../widgets/workout_card.dart';

class ClientHomeScreen extends StatelessWidget {
  const ClientHomeScreen({
    super.key,
    required this.user,
    required this.news,
    required this.workouts,
    required this.clientPlans,
    required this.personalPlans,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
    required this.health,
  });

  final User user;
  final NewsService news;
  final WorkoutService workouts;
  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;
  final HealthService health;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        Text(
          'Zdravo, ${user.firstName}!',
          style: theme.textTheme.headlineSmall,
        ),
        const SizedBox(height: 8),
        const Text('Prijavljeni ste kao klijent.'),
        const SizedBox(height: 24),
        WorkoutCard(
          service: workouts,
          clientPlans: clientPlans,
          personalPlans: personalPlans,
          exercises: exercises,
          muscleGroups: muscleGroups,
          equipmentTypes: equipmentTypes,
        ),
        const SizedBox(height: 24),
        HealthCard(service: health),
        const SizedBox(height: 24),
        LatestNewsSection(service: news),
      ],
    );
  }
}
