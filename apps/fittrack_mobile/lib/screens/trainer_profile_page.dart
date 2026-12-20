import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/catalog_plan_card.dart';
import '../widgets/load_error_view.dart';
import '../widgets/rating_line.dart';
import 'plan_details_page.dart';

/// A trainer's public profile with the rating and the published plans.
class TrainerProfilePage extends StatefulWidget {
  const TrainerProfilePage({
    super.key,
    required this.catalog,
    required this.exercises,
    required this.trainerId,
  });

  final PlanCatalogService catalog;
  final ExerciseService exercises;

  /// Used only in calls to the API, never shown.
  final int trainerId;

  @override
  State<TrainerProfilePage> createState() => _TrainerProfilePageState();
}

class _TrainerProfilePageState extends State<TrainerProfilePage> {
  static const _pageSize = 10;

  final _plans = <CatalogPlan>[];
  TrainerProfile? _profile;
  int _page = 0;
  int _totalCount = 0;
  bool _isLoading = true;
  String? _error;

  late final _filter = CatalogFilter(trainerId: widget.trainerId);

  bool get _hasMore => _plans.length < _totalCount;

  @override
  void initState() {
    super.initState();
    widget.catalog.paymentsCompleted.addListener(_onPaymentCompleted);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.catalog.paymentsCompleted.removeListener(_onPaymentCompleted);
    super.dispose();
  }

  /// A payment was confirmed on a details page: the cards read their paid
  /// state again.
  void _onPaymentCompleted() => _load(reset: true);

  /// The first load fetches the profile and the first page of plans in
  /// parallel; later loads only add the next page.
  Future<void> _load({bool reset = false}) async {
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final results = await Future.wait<Object>([
        widget.catalog.list(page: page, pageSize: _pageSize, filter: _filter),
        if (reset) widget.catalog.trainer(widget.trainerId),
      ]);
      if (!mounted) {
        return;
      }
      final result = results[0] as PagedResult<CatalogPlan>;
      setState(() {
        if (reset) {
          _profile = results[1] as TrainerProfile;
          _plans.clear();
        }
        _plans.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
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

  void _openPlan(CatalogPlan plan) {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => PlanDetailsPage(
          catalog: widget.catalog,
          exercises: widget.exercises,
          planId: plan.id,
          trainerId: plan.trainerId,
          title: plan.name,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final profile = _profile;

    return Scaffold(
      appBar: const PageAppBar(title: 'Trener'),
      body: SafeArea(
        child: profile != null
            ? _buildProfile(Theme.of(context), profile)
            : _error != null
            ? LoadErrorView(message: _error!, onRetry: () => _load(reset: true))
            : const Center(child: CircularProgressIndicator()),
      ),
    );
  }

  Widget _buildProfile(ThemeData theme, TrainerProfile profile) {
    final bio = profile.bio?.trim() ?? '';

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(profile.name, style: theme.textTheme.headlineSmall),
        const SizedBox(height: 8),
        RatingLine(average: profile.averageRating, count: profile.reviewCount),
        const SizedBox(height: 16),
        Text(
          bio.isEmpty ? 'Trener još nije dodao opis.' : bio,
          style: theme.textTheme.bodyMedium,
        ),
        const SizedBox(height: 24),
        Text(
          'Objavljeni planovi (${profile.publishedPlanCount})',
          style: theme.textTheme.titleMedium,
        ),
        const SizedBox(height: 8),
        if (_plans.isEmpty && !_isLoading && _error == null)
          Text(
            'Trener trenutno nema objavljenih planova.',
            style: theme.textTheme.bodyMedium,
          ),
        for (final plan in _plans)
          CatalogPlanCard(plan: plan, onTap: () => _openPlan(plan)),
        if (_isLoading)
          const Padding(
            padding: EdgeInsets.all(16),
            child: Center(child: CircularProgressIndicator()),
          )
        else if (_error != null)
          Column(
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
          )
        else if (_hasMore)
          TextButton(onPressed: _load, child: const Text('Učitaj još')),
      ],
    );
  }
}
