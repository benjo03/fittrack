import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/health_card.dart';
import '../widgets/latest_news_section.dart';
import '../widgets/progress_card.dart';
import '../widgets/recommendation_card.dart';
import '../widgets/workout_card.dart';
import '../workout/active_workout_controller.dart';

class ClientHomeScreen extends StatefulWidget {
  const ClientHomeScreen({
    super.key,
    required this.user,
    required this.news,
    required this.activeWorkout,
    required this.clientPlans,
    required this.personalPlans,
    required this.exercises,
    required this.muscleGroups,
    required this.equipmentTypes,
    required this.health,
    required this.progress,
    required this.recommendations,
    required this.onEditProfile,
  });

  final User user;
  final NewsService news;
  final ActiveWorkoutController activeWorkout;
  final ClientPlanService clientPlans;
  final PersonalPlanService personalPlans;
  final ExerciseService exercises;
  final ReferenceDataService muscleGroups;
  final ReferenceDataService equipmentTypes;
  final HealthService health;
  final ProgressService progress;
  final RecommendationService recommendations;
  final Future<void> Function() onEditProfile;

  @override
  State<ClientHomeScreen> createState() => _ClientHomeScreenState();
}

class _ClientHomeScreenState extends State<ClientHomeScreen> {
  // A new key makes the recommendation card read the server again.
  int _recommendationVersion = 0;

  // The workout page may also be opened from the bar below this screen.
  @override
  void initState() {
    super.initState();
    widget.activeWorkout.pageClosed.addListener(_refreshRecommendation);
  }

  @override
  void dispose() {
    widget.activeWorkout.pageClosed.removeListener(_refreshRecommendation);
    super.dispose();
  }

  void _refreshRecommendation() {
    if (mounted) {
      setState(() => _recommendationVersion++);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        Text(
          'Zdravo, ${widget.user.firstName}!',
          style: theme.textTheme.headlineSmall,
        ),
        const SizedBox(height: 8),
        const Text('Prijavljeni ste kao klijent.'),
        const SizedBox(height: 24),
        WorkoutCard(
          controller: widget.activeWorkout,
          clientPlans: widget.clientPlans,
          personalPlans: widget.personalPlans,
          exercises: widget.exercises,
          muscleGroups: widget.muscleGroups,
          equipmentTypes: widget.equipmentTypes,
          onReturned: _refreshRecommendation,
        ),
        const SizedBox(height: 24),
        HealthCard(service: widget.health, onReturned: _refreshRecommendation),
        const SizedBox(height: 24),
        RecommendationCard(
          key: ValueKey(_recommendationVersion),
          service: widget.recommendations,
          onEditProfile: widget.onEditProfile,
        ),
        const SizedBox(height: 24),
        ProgressCard(service: widget.progress, exercises: widget.exercises),
        const SizedBox(height: 24),
        LatestNewsSection(service: widget.news),
      ],
    );
  }
}
