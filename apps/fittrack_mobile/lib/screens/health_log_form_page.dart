import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Adds the entry of one day or changes or deletes an existing one. The page
/// closes with the message that the list shows; the list reads the server again.
class HealthLogFormPage extends StatefulWidget {
  const HealthLogFormPage({
    super.key,
    required this.service,
    this.entry,
    this.takenDays = const {},
  });

  final HealthService service;

  /// The entry to change; null for a new one.
  final HealthLogEntry? entry;

  /// Days of the list that already have an entry, so a new entry opens on a
  /// free day.
  final Set<DateTime> takenDays;

  @override
  State<HealthLogFormPage> createState() => _HealthLogFormPageState();
}

class _HealthLogFormPageState extends State<HealthLogFormPage> with ServerForm {
  static const _sendingReason = 'Unos se snima.';
  static const _deletingReason = 'Unos se briše.';
  static final _firstDate = DateTime(2000);
  static const _maxSearchDays = 366;

  late final _weight = TextEditingController(text: _initialWeight);
  late final _calories = TextEditingController(text: _initialCalories);
  late final _dateText = TextEditingController(text: formatDate(_date));
  late DateTime _date = widget.entry?.date ?? _firstFreeDay();

  bool _isDirty = false;
  bool _isDeleting = false;

  String get _initialWeight =>
      widget.entry == null ? '' : WorkoutFormat.weight(widget.entry!.weightKg);
  String get _initialCalories => widget.entry?.caloriesKcal.toString() ?? '';

  static DateTime _today() {
    final now = DateTime.now();
    return DateTime(now.year, now.month, now.day);
  }

  DateTime _firstFreeDay() {
    var day = _today();
    for (var i = 0; i < _maxSearchDays; i++) {
      if (!widget.takenDays.contains(day)) {
        return day;
      }
      day = DateTime(day.year, day.month, day.day - 1);
    }
    return _today();
  }

  @override
  void dispose() {
    _weight.dispose();
    _calories.dispose();
    _dateText.dispose();
    super.dispose();
  }

  void _onChanged() {
    final entry = widget.entry;
    final isDirty = entry == null
        ? _weight.text.isNotEmpty ||
              _calories.text.isNotEmpty ||
              _date != _firstFreeDay()
        : _weight.text != _initialWeight ||
              _calories.text != _initialCalories ||
              _date != entry.date;
    if (isDirty != _isDirty) {
      setState(() => _isDirty = isDirty);
    }
  }

  Future<void> _pickDate() async {
    final picked = await showDatePicker(
      context: context,
      initialDate: _date,
      firstDate: _firstDate,
      lastDate: _today(),
      helpText: 'Datum unosa',
    );
    if (picked == null || !mounted) {
      return;
    }
    _dateText.text = formatDate(picked);
    setState(() => _date = picked);
    _onChanged();
  }

  Future<void> _submit() =>
      submitForm({'date', 'weightKg', 'caloriesKcal'}, () async {
        final navigator = Navigator.of(context);
        final weight = HealthValidators.parseWeight(_weight.text)!;
        final calories = int.parse(_calories.text.trim());
        final entry = widget.entry;
        if (entry == null) {
          await widget.service.create(
            date: _date,
            weightKg: weight,
            caloriesKcal: calories,
          );
        } else {
          await widget.service.update(
            entry.id,
            date: _date,
            weightKg: weight,
            caloriesKcal: calories,
          );
        }
        navigator.pop(
          entry == null
              ? 'Unos za ${formatDate(_date)} je sačuvan.'
              : 'Unos za ${formatDate(_date)} je izmijenjen.',
        );
      });

  Future<void> _delete() async {
    final entry = widget.entry!;
    final confirmed = await showConfirmDialog(
      context,
      title: 'Obrisati unos?',
      message:
          'Unos za ${formatDate(entry.date)} bit će trajno obrisan. '
          'Ova radnja se ne može poništiti.',
      confirmLabel: 'Obriši',
    );
    if (!confirmed || !mounted) {
      return;
    }
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _isDeleting = true);
    try {
      await widget.service.delete(entry.id);
      navigator.pop('Unos za ${formatDate(entry.date)} je obrisan.');
    } on ApiException catch (error) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(error.message)));
    } finally {
      if (mounted) {
        setState(() => _isDeleting = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final isNew = widget.entry == null;
    final today = _today();

    return FormPage(
      title: isNew ? 'Novi unos' : 'Izmjena unosa',
      formKey: formKey,
      blockedReason: isSending
          ? _sendingReason
          : _isDeleting
          ? _deletingReason
          : null,
      isDirty: _isDirty,
      onChanged: _onChanged,
      children: [
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _dateText,
            readOnly: true,
            onTap: _pickDate,
            decoration: const InputDecoration(
              labelText: 'Datum',
              suffixIcon: Icon(Icons.calendar_today),
              errorMaxLines: 3,
            ),
            validator: (_) => HealthValidators.date(_date, today),
            forceErrorText: serverError('date'),
          ),
        ),
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _weight,
            decoration: const InputDecoration(
              labelText: 'Težina (kg)',
              helperText: 'Od 20 do 500 kg, npr. 80,5.',
              errorMaxLines: 3,
            ),
            validator: HealthValidators.weight,
            forceErrorText: serverError('weightKg'),
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            textInputAction: TextInputAction.next,
            inputFormatters: [
              FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]')),
            ],
          ),
        ),
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _calories,
            decoration: const InputDecoration(
              labelText: 'Uneseno kalorija (kcal)',
              helperText: 'Od 500 do 10000 kcal za taj dan.',
              errorMaxLines: 3,
            ),
            validator: HealthValidators.calories,
            forceErrorText: serverError('caloriesKcal'),
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
          ),
        ),
        const SizedBox(height: 8),
        SubmitButton(
          label: 'Sačuvaj unos',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
        if (!isNew) ...[
          const SizedBox(height: 8),
          OutlinedButton.icon(
            onPressed: isSending || _isDeleting ? null : _delete,
            icon: const Icon(Icons.delete_outline),
            label: const Text('Obriši unos'),
          ),
        ],
      ],
    );
  }
}
