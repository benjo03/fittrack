import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Changes one set of a finished workout: weight, repetitions, RIR and whether
/// it is a warm-up. The page closes with the workout the server answers with.
class WorkoutSetEditPage extends StatefulWidget {
  const WorkoutSetEditPage({
    super.key,
    required this.service,
    required this.workoutId,
    required this.exercise,
    required this.set,
    required this.setLabel,
  });

  final WorkoutService service;
  final int workoutId;
  final WorkoutExercise exercise;
  final WorkoutSet set;

  /// How the set is named on screen, for example "2. serija".
  final String setLabel;

  @override
  State<WorkoutSetEditPage> createState() => _WorkoutSetEditPageState();
}

class _WorkoutSetEditPageState extends State<WorkoutSetEditPage>
    with ServerForm {
  static const _sendingReason = 'Serija se snima.';

  late final _weight = TextEditingController(
    text: widget.set.weightKg == 0
        ? ''
        : WorkoutFormat.weight(widget.set.weightKg),
  );
  late final _reps = TextEditingController(
    text: widget.set.reps?.toString() ?? '',
  );
  late final _rir = TextEditingController(
    text: widget.set.rir?.toString() ?? '',
  );
  late bool _isWarmUp = widget.set.isWarmUp;

  bool get _isDirty =>
      _weight.text != _initialWeight ||
      _reps.text != (widget.set.reps?.toString() ?? '') ||
      _rir.text != (widget.set.rir?.toString() ?? '') ||
      _isWarmUp != widget.set.isWarmUp;

  String get _initialWeight =>
      widget.set.weightKg == 0 ? '' : WorkoutFormat.weight(widget.set.weightKg);

  @override
  void dispose() {
    _weight.dispose();
    _reps.dispose();
    _rir.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm(
    {'weightKg', 'reps', 'rir', 'setType'},
    () async {
      final updated = await widget.service.updateSet(
        widget.workoutId,
        widget.exercise.id,
        widget.set.id,
        setType: _isWarmUp ? SetTypes.warmUp : SetTypes.normal,
        weightKg: WorkoutValidators.parseWeight(_weight.text) ?? 0,
        reps: int.parse(_reps.text.trim()),
        rir: int.tryParse(_rir.text.trim()),
      );
      if (!mounted) {
        return;
      }
      ScaffoldMessenger.of(context)
        ..hideCurrentSnackBar()
        ..showSnackBar(
          SnackBar(
            content: Text(
              'Serija vježbe "${widget.exercise.exerciseName}" je izmijenjena.',
            ),
          ),
        );
      Navigator.of(context).pop(updated);
    },
  );

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: '${widget.exercise.exerciseName}: ${widget.setLabel}',
      formKey: formKey,
      isDirty: _isDirty,
      blockedReason: isSending ? _sendingReason : null,
      onChanged: () => setState(() {}),
      children: [
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _weight,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            inputFormatters: [
              FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]')),
            ],
            decoration: const InputDecoration(
              labelText: 'Težina (kg)',
              helperText: 'Od 0 do 1000 kg, zarez ili tačka za decimale.',
              errorMaxLines: 3,
            ),
            validator: (value) =>
                serverError('weightKg') ?? WorkoutValidators.weight(value),
          ),
        ),
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _reps,
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            decoration: const InputDecoration(
              labelText: 'Ponavljanja',
              helperText: 'Cijeli broj od 1 do 100.',
              errorMaxLines: 3,
            ),
            validator: (value) =>
                serverError('reps') ??
                WorkoutValidators.reps(int.tryParse(value?.trim() ?? '')),
          ),
        ),
        Padding(
          padding: const EdgeInsets.only(bottom: 8),
          child: TextFormField(
            controller: _rir,
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            decoration: const InputDecoration(
              labelText: 'RIR (nije obavezan)',
              helperText: 'Cijeli broj od 0 do 10.',
              errorMaxLines: 3,
            ),
            validator: (value) =>
                serverError('rir') ??
                WorkoutValidators.rir(int.tryParse(value?.trim() ?? '')),
          ),
        ),
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          title: const Text('Zagrijavanje'),
          subtitle: const Text(
            'Serija zagrijavanja ne ulazi u ukupni volumen.',
          ),
          value: _isWarmUp,
          onChanged: isSending
              ? null
              : (value) => setState(() => _isWarmUp = value),
        ),
        const SizedBox(height: 16),
        SubmitButton(
          label: 'Sačuvaj seriju',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
