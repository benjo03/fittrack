import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Opens the filter sheet and returns the new filter, or null when it was
/// closed without applying.
Future<CatalogFilter?> showCatalogFilterSheet(
  BuildContext context, {
  required CatalogFilter filter,
  required List<ReferenceOption> splitTypes,
}) => showModalBottomSheet<CatalogFilter>(
  context: context,
  isScrollControlled: true,
  showDragHandle: true,
  builder: (_) => _CatalogFilterSheet(filter: filter, splitTypes: splitTypes),
);

class _CatalogFilterSheet extends StatefulWidget {
  const _CatalogFilterSheet({required this.filter, required this.splitTypes});

  final CatalogFilter filter;
  final List<ReferenceOption> splitTypes;

  @override
  State<_CatalogFilterSheet> createState() => _CatalogFilterSheetState();
}

class _CatalogFilterSheetState extends State<_CatalogFilterSheet> {
  final _formKey = GlobalKey<FormState>();
  late final _minWeeks = TextEditingController(
    text: widget.filter.minWeeks?.toString() ?? '',
  );
  late final _maxWeeks = TextEditingController(
    text: widget.filter.maxWeeks?.toString() ?? '',
  );
  late final _minPrice = TextEditingController(
    text: _priceText(widget.filter.minPrice),
  );
  late final _maxPrice = TextEditingController(
    text: _priceText(widget.filter.maxPrice),
  );
  late int? _splitTypeId = widget.filter.splitTypeId;

  static String _priceText(double? value) =>
      value == null ? '' : PlanValidators.formatPrice(value);

  @override
  void dispose() {
    _minWeeks.dispose();
    _maxWeeks.dispose();
    _minPrice.dispose();
    _maxPrice.dispose();
    super.dispose();
  }

  void _apply() {
    if (!_formKey.currentState!.validate()) {
      return;
    }
    Navigator.of(context).pop(
      widget.filter.withSheetFilters(
        splitTypeId: _splitTypeId,
        minWeeks: int.tryParse(_minWeeks.text.trim()),
        maxWeeks: int.tryParse(_maxWeeks.text.trim()),
        minPrice: PlanValidators.parsePrice(_minPrice.text),
        maxPrice: PlanValidators.parsePrice(_maxPrice.text),
      ),
    );
  }

  void _clear() =>
      Navigator.of(context)
          .pop(widget.filter.copyWith(clearSheetFilters: true));

  Widget _range({
    required String label,
    required String helper,
    required TextEditingController from,
    required TextEditingController to,
    required String? Function(String?) validate,
    required String? Function(String?, String?) order,
    String? suffix,
    bool decimal = false,
  }) {
    final keyboard = TextInputType.numberWithOptions(decimal: decimal);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: Theme.of(context).textTheme.titleSmall),
        const SizedBox(height: 8),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: TextFormField(
                controller: from,
                keyboardType: keyboard,
                decoration: InputDecoration(
                  labelText: 'Od',
                  helperText: helper,
                  suffixText: suffix,
                ),
                validator: (value) => validate(value) ?? order(value, to.text),
              ),
            ),
            const SizedBox(width: 16),
            Expanded(
              child: TextFormField(
                controller: to,
                keyboardType: keyboard,
                decoration: InputDecoration(
                  labelText: 'Do',
                  helperText: helper,
                  suffixText: suffix,
                ),
                validator: validate,
              ),
            ),
          ],
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final canClear = widget.filter.hasSheetFilters;

    return Padding(
      padding: EdgeInsets.only(
        left: 24,
        right: 24,
        bottom: MediaQuery.viewInsetsOf(context).bottom + 16,
      ),
      child: SingleChildScrollView(
        child: Form(
          key: _formKey,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text('Filteri', style: theme.textTheme.titleLarge),
                  ),
                  IconButton(
                    icon: const Icon(Icons.close),
                    tooltip: 'Zatvori',
                    onPressed: () => Navigator.of(context).pop(),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              DropdownButtonFormField<int?>(
                initialValue: _splitTypeId,
                isExpanded: true,
                decoration: const InputDecoration(labelText: 'Vrsta splita'),
                items: [
                  const DropdownMenuItem<int?>(
                    value: null,
                    child: Text('Sve vrste splita'),
                  ),
                  for (final option in widget.splitTypes)
                    DropdownMenuItem<int?>(
                      value: option.id,
                      child: Text(option.name),
                    ),
                ],
                onChanged: (value) => setState(() => _splitTypeId = value),
              ),
              const SizedBox(height: 16),
              _range(
                label: 'Trajanje (sedmice)',
                helper: '${PlanLimits.minWeeks} do ${PlanLimits.maxWeeks}',
                from: _minWeeks,
                to: _maxWeeks,
                validate: PlanValidators.optionalWeeks,
                order: PlanValidators.weeksOrder,
              ),
              const SizedBox(height: 16),
              _range(
                label: 'Cijena',
                helper: 'Npr. 9,99',
                from: _minPrice,
                to: _maxPrice,
                validate: PlanValidators.optionalPrice,
                order: PlanValidators.priceOrder,
                suffix: PriceFormat.currencyLabel,
                decimal: true,
              ),
              const SizedBox(height: 24),
              FilledButton(onPressed: _apply, child: const Text('Primijeni')),
              const SizedBox(height: 8),
              Tooltip(
                message: canClear ? '' : 'Nijedan filter nije postavljen.',
                child: OutlinedButton(
                  onPressed: canClear ? _clear : null,
                  child: const Text('Poništi filtere'),
                ),
              ),
              if (!canClear)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Text(
                    'Nijedan filter nije postavljen.',
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: theme.colorScheme.onSurfaceVariant,
                    ),
                    textAlign: TextAlign.center,
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}
