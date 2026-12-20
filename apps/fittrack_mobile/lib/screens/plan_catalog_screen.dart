import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../payments/payment_sheet.dart';
import '../widgets/catalog_filter_sheet.dart';
import '../widgets/catalog_plan_card.dart';
import '../widgets/load_error_view.dart';
import 'plan_details_page.dart';

/// The plans a client can browse: search, sort, filters and paging against the
/// server. Tapping a plan opens its details.
class PlanCatalogScreen extends StatefulWidget {
  const PlanCatalogScreen({
    super.key,
    required this.catalog,
    required this.exercises,
    required this.splitTypes,
    this.presentPaymentSheet = presentStripePaymentSheet,
  });

  final PlanCatalogService catalog;
  final ExerciseService exercises;
  final ReferenceDataService splitTypes;

  /// Handed to the details page. Tests pass a fake.
  final PaymentSheetPresenter presentPaymentSheet;

  @override
  State<PlanCatalogScreen> createState() => _PlanCatalogScreenState();
}

class _PlanCatalogScreenState extends State<PlanCatalogScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);
  static const _loadMoreDistance = 300.0;

  final _search = TextEditingController();
  final _scroll = ScrollController();
  final _items = <CatalogPlan>[];
  Timer? _searchTimer;

  CatalogFilter _filter = const CatalogFilter();
  List<ReferenceOption>? _splitTypeOptions;
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  bool _isLoading = false;
  String? _error;

  bool get _hasMore => _items.length < _totalCount;

  bool get _isFiltered =>
      _filter.hasSheetFilters || _filter.search.trim().isNotEmpty;

  @override
  void initState() {
    super.initState();
    _scroll.addListener(_onScroll);
    widget.catalog.paymentsCompleted.addListener(_onPaymentCompleted);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.catalog.paymentsCompleted.removeListener(_onPaymentCompleted);
    _searchTimer?.cancel();
    _search.dispose();
    _scroll.dispose();
    super.dispose();
  }

  /// A payment was confirmed on a details page: the cards read their paid
  /// state again.
  void _onPaymentCompleted() => _load(reset: true);

  void _onScroll() {
    if (_scroll.hasClients &&
        _scroll.position.extentAfter < _loadMoreDistance &&
        _hasMore &&
        !_isLoading &&
        _error == null) {
      _load();
    }
  }

  /// Loads a page; the first load also loads the split types, in parallel.
  Future<void> _load({bool reset = false}) async {
    final loadId = ++_loadCount;
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
      if (reset) {
        _items.clear();
        _page = 0;
        _totalCount = 0;
      }
    });
    try {
      final needsOptions = _splitTypeOptions == null;
      final results = await Future.wait<Object>([
        widget.catalog.list(page: page, pageSize: _pageSize, filter: _filter),
        if (needsOptions) widget.splitTypes.listAll(),
      ]);
      if (!mounted || loadId != _loadCount) {
        return;
      }
      final result = results[0] as PagedResult<CatalogPlan>;
      setState(() {
        if (needsOptions) {
          _splitTypeOptions = results[1] as List<ReferenceOption>;
        }
        _items.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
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

  void _onSearchChanged(String value) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, () {
      _filter = _filter.copyWith(search: value);
      _load(reset: true);
    });
  }

  void _apply(CatalogFilter filter) {
    _filter = filter;
    _load(reset: true);
  }

  Future<void> _openFilters() async {
    final options = _splitTypeOptions;
    if (options == null) {
      return;
    }
    final result = await showCatalogFilterSheet(
      context,
      filter: _filter,
      splitTypes: options,
    );
    if (result != null && mounted) {
      _apply(result);
    }
  }

  void _openDetails(CatalogPlan plan) {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (_) => PlanDetailsPage(
          catalog: widget.catalog,
          exercises: widget.exercises,
          planId: plan.id,
          trainerId: plan.trainerId,
          title: plan.name,
          presentPaymentSheet: widget.presentPaymentSheet,
        ),
      ),
    );
  }

  String _splitTypeName(int id) => _splitTypeOptions!
      .firstWhere(
        (option) => option.id == id,
        orElse: () => const ReferenceOption(id: 0, name: 'Split'),
      )
      .name;

  List<Widget> _filterChips() {
    final filter = _filter;
    String range(String? from, String? to, String unit) =>
        from != null && to != null
        ? '$from–$to $unit'
        : from != null
        ? 'od $from $unit'
        : 'do $to $unit';

    Widget chip(String label, CatalogFilter Function() without) =>
        InputChip(label: Text(label), onDeleted: () => _apply(without()));

    CatalogFilter keep({
      bool split = true,
      bool weeks = true,
      bool price = true,
    }) => filter.withSheetFilters(
      splitTypeId: split ? filter.splitTypeId : null,
      minWeeks: weeks ? filter.minWeeks : null,
      maxWeeks: weeks ? filter.maxWeeks : null,
      minPrice: price ? filter.minPrice : null,
      maxPrice: price ? filter.maxPrice : null,
    );

    return [
      if (filter.splitTypeId != null)
        chip(_splitTypeName(filter.splitTypeId!), () => keep(split: false)),
      if (filter.minWeeks != null || filter.maxWeeks != null)
        chip(
          range(
            filter.minWeeks?.toString(),
            filter.maxWeeks?.toString(),
            'sedmica',
          ),
          () => keep(weeks: false),
        ),
      if (filter.minPrice != null || filter.maxPrice != null)
        chip(
          range(
            filter.minPrice == null
                ? null
                : PriceFormat.format(filter.minPrice!),
            filter.maxPrice == null
                ? null
                : PriceFormat.format(filter.maxPrice!),
            '',
          ).trim(),
          () => keep(price: false),
        ),
    ];
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final chips = _splitTypeOptions == null ? <Widget>[] : _filterChips();

    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 16, 16, 0),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          TextField(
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
                        setState(() {});
                      },
                    ),
            ),
            onChanged: (value) {
              setState(() {});
              _onSearchChanged(value);
            },
          ),
          const SizedBox(height: 12),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: DropdownButtonFormField<PlanSort>(
                  initialValue: _filter.sort,
                  isExpanded: true,
                  decoration: const InputDecoration(labelText: 'Sortiranje'),
                  items: [
                    for (final sort in PlanSort.values)
                      DropdownMenuItem(value: sort, child: Text(sort.label)),
                  ],
                  onChanged: (sort) {
                    if (sort != null) {
                      _apply(_filter.copyWith(sort: sort));
                    }
                  },
                ),
              ),
              const SizedBox(width: 12),
              Padding(
                padding: const EdgeInsets.only(top: 4),
                child: Tooltip(
                  message: _splitTypeOptions == null
                      ? 'Filteri su dostupni nakon učitavanja.'
                      : 'Filteri',
                  child: Badge(
                    isLabelVisible: _filter.hasSheetFilters,
                    child: IconButton.filledTonal(
                      icon: const Icon(Icons.filter_list),
                      onPressed: _splitTypeOptions == null
                          ? null
                          : _openFilters,
                    ),
                  ),
                ),
              ),
            ],
          ),
          if (chips.isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(top: 8),
              child: Wrap(spacing: 8, runSpacing: 4, children: chips),
            ),
          const SizedBox(height: 12),
          Expanded(child: _buildBody(theme)),
        ],
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: () => _load(reset: true));
      }
      if (_isLoading) {
        return const Center(child: CircularProgressIndicator());
      }
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              _isFiltered
                  ? 'Nijedan plan ne odgovara odabranim filterima ili pretrazi.'
                  : 'Trenutno nema objavljenih planova.',
              style: theme.textTheme.bodyLarge,
              textAlign: TextAlign.center,
            ),
            if (_filter.hasSheetFilters) ...[
              const SizedBox(height: 12),
              OutlinedButton(
                onPressed: () =>
                    _apply(_filter.copyWith(clearSheetFilters: true)),
                child: const Text('Poništi filtere'),
              ),
            ],
          ],
        ),
      );
    }

    return RefreshIndicator(
      onRefresh: () => _load(reset: true),
      child: ListView.builder(
        controller: _scroll,
        physics: const AlwaysScrollableScrollPhysics(),
        itemCount: _items.length + 1,
        itemBuilder: (context, index) => index == _items.length
            ? _buildFooter(theme)
            : CatalogPlanCard(
                plan: _items[index],
                onTap: () => _openDetails(_items[index]),
              ),
      ),
    );
  }

  Widget _buildFooter(ThemeData theme) {
    if (_isLoading) {
      return const Padding(
        padding: EdgeInsets.all(16),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    if (_error != null) {
      return Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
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
        ),
      );
    }
    return const SizedBox(height: 16);
  }
}
