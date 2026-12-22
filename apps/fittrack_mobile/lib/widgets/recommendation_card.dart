import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'load_error_view.dart';

/// The "Preporuka kalorija" card of a client's Početna.
class RecommendationCard extends StatefulWidget {
  const RecommendationCard({
    super.key,
    required this.service,
    required this.onEditProfile,
  });

  final RecommendationService service;

  /// Opens the profile form; the card reads the server again afterwards.
  final Future<void> Function() onEditProfile;

  static const disclaimer = 'Ovo je procjena, a ne medicinski savjet.';

  @override
  State<RecommendationCard> createState() => _RecommendationCardState();
}

class _RecommendationCardState extends State<RecommendationCard> {
  Recommendation? _recommendation;
  bool _isLoading = true;
  String? _error;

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
      final recommendation = await widget.service.current();
      if (mounted) {
        setState(() => _recommendation = recommendation);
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

  Future<void> _editProfile() async {
    await widget.onEditProfile();
    if (mounted) {
      await _load();
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    'Preporuka kalorija',
                    style: theme.textTheme.titleMedium,
                  ),
                ),
                IconButton(
                  onPressed: _isLoading ? null : _load,
                  tooltip: _isLoading
                      ? 'Preporuka se učitava.'
                      : 'Osvježi preporuku',
                  icon: const Icon(Icons.refresh),
                ),
              ],
            ),
            ..._content(theme),
            const SizedBox(height: 8),
            Text(
              RecommendationCard.disclaimer,
              style: theme.textTheme.bodySmall,
            ),
          ],
        ),
      ),
    );
  }

  List<Widget> _content(ThemeData theme) {
    if (_isLoading && _recommendation == null) {
      return const [Center(child: CircularProgressIndicator())];
    }
    final error = _error;
    if (error != null) {
      return [LoadErrorView(message: error, onRetry: _load)];
    }
    final recommendation = _recommendation;
    if (recommendation == null) {
      return const [];
    }

    return switch (recommendation.status) {
      RecommendationStatuses.profileIncomplete => [
        Text(
          'Dopunite profil: '
          '${recommendation.missingFields.map(ProfileFields.label).join(', ')}.',
        ),
        const SizedBox(height: 8),
        FilledButton.icon(
          onPressed: () => unawaited(_editProfile()),
          icon: const Icon(Icons.edit_outlined),
          label: const Text('Uredi profil'),
        ),
      ],
      RecommendationStatuses.noWeight => const [
        Text('Unesite bar jednu težinu u dnevnik zdravlja.'),
      ],
      _ => _ready(theme, recommendation),
    };
  }

  List<Widget> _ready(ThemeData theme, Recommendation recommendation) {
    final phase = recommendation.phase;
    final warning = recommendation.goalWarning;
    final explanation = recommendation.explanationDetails;
    return [
      Text(
        '${recommendation.recommendedCalories} kcal dnevno',
        style: theme.textTheme.headlineMedium,
      ),
      if (warning != null) _GoalWarning(message: warning),
      Text('Procjena održavanja: ${recommendation.maintenanceCalories} kcal'),
      if (phase != null)
        Text(RecommenderPhases.label(phase), style: theme.textTheme.labelLarge),
      if (explanation != null) ...[
        const SizedBox(height: 8),
        Text(explanation),
      ],
      for (final factor in recommendation.factors)
        ListTile(
          contentPadding: EdgeInsets.zero,
          dense: true,
          leading: Icon(
            factor.kcal > 0 ? Icons.arrow_upward : Icons.arrow_downward,
          ),
          title: Text(factor.text),
        ),
    ];
  }
}

class _GoalWarning extends StatelessWidget {
  const _GoalWarning({required this.message});

  final String message;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final color = theme.colorScheme.onErrorContainer;

    return Card.filled(
      color: theme.colorScheme.errorContainer,
      margin: const EdgeInsets.symmetric(vertical: 8),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.warning_amber_rounded, color: color),
            const SizedBox(width: 12),
            Expanded(
              child: Text(
                message,
                style: theme.textTheme.bodyMedium?.copyWith(color: color),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
