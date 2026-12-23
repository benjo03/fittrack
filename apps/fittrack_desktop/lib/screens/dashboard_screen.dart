import 'dart:math';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/revenue_chart.dart';

/// The admin's start page: all-time totals, then the revenue and the best
/// trainers of the chosen period.
class DashboardScreen extends StatefulWidget {
  const DashboardScreen({super.key, required this.service});

  final DashboardService service;

  static const noRevenueMessage = 'Nema prihoda u odabranom periodu.';
  static const loadingReason = 'Učitavanje je u toku.';

  @override
  State<DashboardScreen> createState() => _DashboardScreenState();
}

class _DashboardScreenState extends State<DashboardScreen> {
  int _months = DashboardService.defaultPeriod;
  Dashboard? _dashboard;
  String? _error;
  bool _isLoading = true;
  int _loadCount = 0;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load({bool refresh = false}) async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final dashboard = await widget.service.load(
        months: _months,
        refresh: refresh,
      );
      if (mounted && loadId == _loadCount) {
        setState(() => _dashboard = dashboard);
      }
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        // Old numbers would stand under the new period.
        setState(() {
          _dashboard = null;
          _error = error.message;
        });
      }
    } finally {
      if (mounted && loadId == _loadCount) {
        setState(() => _isLoading = false);
      }
    }
  }

  void _selectPeriod(int? months) {
    if (months == null || months == _months) {
      return;
    }
    _months = months;
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final dashboard = _dashboard;

    return Scaffold(
      appBar: const PageAppBar(title: 'Početna'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              children: [
                SizedBox(
                  width: 240,
                  child: DropdownButtonFormField<int>(
                    initialValue: _months,
                    isExpanded: true,
                    decoration: const InputDecoration(labelText: 'Period'),
                    items: [
                      for (final months in DashboardService.periods)
                        DropdownMenuItem<int>(
                          value: months,
                          child: Text('Zadnjih $months mjeseci'),
                        ),
                    ],
                    onChanged: _selectPeriod,
                  ),
                ),
                const Spacer(),
                if (dashboard != null) ...[
                  Text('Podaci od ${formatTime(dashboard.generatedAt)}'),
                  const SizedBox(width: 16),
                ],
                DisabledWithReasonButton(
                  onPressed: () => _load(refresh: true),
                  disabledReason: _isLoading
                      ? DashboardScreen.loadingReason
                      : null,
                  child: const Text('Osvježi'),
                ),
              ],
            ),
            const SizedBox(height: 16),
            if (_isLoading && dashboard != null)
              const LinearProgressIndicator(),
            Expanded(child: _buildBody(Theme.of(context))),
          ],
        ),
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    final dashboard = _dashboard;
    final error = _error;

    if (error != null) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(error, style: TextStyle(color: theme.colorScheme.error)),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: () => _load(refresh: true),
              child: const Text('Pokušaj ponovo'),
            ),
          ],
        ),
      );
    }
    if (dashboard == null) {
      return const Center(child: CircularProgressIndicator());
    }

    final hasRevenue = dashboard.monthlyRevenue.any(
      (month) => month.revenue > 0,
    );

    return SingleChildScrollView(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Wrap(
            spacing: 16,
            runSpacing: 16,
            children: [
              _TotalCard(
                title: 'Ukupan prihod',
                value: PriceFormat.format(dashboard.totalRevenue),
              ),
              _TotalCard(
                title: 'Aktivni planovi',
                value: '${dashboard.activePlans}',
              ),
              _TotalCard(title: 'Treneri', value: '${dashboard.trainers}'),
              _TotalCard(title: 'Klijenti', value: '${dashboard.clients}'),
            ],
          ),
          const SizedBox(height: 32),
          Text('Prihod po mjesecima', style: theme.textTheme.titleLarge),
          const SizedBox(height: 16),
          if (hasRevenue)
            RevenueChart(months: dashboard.monthlyRevenue)
          else
            const Text(DashboardScreen.noRevenueMessage),
          const SizedBox(height: 32),
          Text('Top 5 trenera po prihodu', style: theme.textTheme.titleLarge),
          const SizedBox(height: 8),
          if (dashboard.topTrainers.isEmpty)
            const Text(DashboardScreen.noRevenueMessage)
          else
            ..._buildTopTrainers(dashboard.topTrainers),
        ],
      ),
    );
  }

  List<Widget> _buildTopTrainers(List<TopTrainer> trainers) {
    final highest = trainers.map((trainer) => trainer.revenue).reduce(max);

    return [
      for (final (index, trainer) in trainers.indexed)
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: Text('${index + 1}.'),
          title: Text(trainer.trainerName),
          subtitle: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text('Prodanih planova: ${trainer.soldPlans}'),
              const SizedBox(height: 4),
              LinearProgressIndicator(value: trainer.revenue / highest),
            ],
          ),
          trailing: Text(PriceFormat.format(trainer.revenue)),
        ),
    ];
  }
}

class _TotalCard extends StatelessWidget {
  const _TotalCard({required this.title, required this.value});

  final String title;
  final String value;

  @override
  Widget build(BuildContext context) {
    final textTheme = Theme.of(context).textTheme;

    return SizedBox(
      width: 220,
      child: Card(
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: textTheme.titleSmall),
              const SizedBox(height: 8),
              Text(value, style: textTheme.headlineSmall),
            ],
          ),
        ),
      ),
    );
  }
}
