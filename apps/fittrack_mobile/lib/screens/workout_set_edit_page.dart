import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';
import '../widgets/unilateral_sides.dart';

/// Changes one set of a finished workout: weight, repetitions (per side when
/// unilateral), RIR and whether it is a warm-up. The page closes with the workout the server answers with.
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
  late final _repsLeft = TextEditingController(
    text: widget.set.repsLeft?.toString() ?? '',
  );
  late final _repsRight = TextEditingController(
    text: widget.set.repsRight?.toString() ?? '',
  );
  late bool _isUnilateral = widget.set.isUnilateral;

  bool get _isDirty =>
      _weight.text != _initialWeight ||
      _reps.text != (widget.set.reps?.toString() ?? '') ||
      _repsLeft.text != (widget.set.repsLeft?.toString() ?? '') ||
      _repsRight.text != (widget.set.repsRight?.toString() ?? '') ||
      _rir.text != (widget.set.rir?.toString() ?? '') ||
      _isWarmUp != widget.set.isWarmUp ||
      _isUnilateral != widget.set.isUnilateral;

  static int? _number(TextEditingController field) =>
      int.tryParse(field.text.trim());

  /// Switching on fills both sides from the reps; switching off keeps the
  /// higher side.
  Future<void> _setUnilateral(bool value) async {
    if (value) {
      setState(() {
        _repsLeft.text = _reps.text;
        _repsRight.text = _reps.text;
        _reps.clear();
        _isUnilateral = true;
      });
      return;
    }
    final left = _number(_repsLeft);
    final right = _number(_repsRight);
    final confirmed = await confirmUnilateralOff(
      context,
      left: left,
      right: right,
    );
    if (!confirmed || !mounted) {
      return;
    }
    setState(() {
      _reps.text = higherSide(left, right)?.toString() ?? '';
      _repsLeft.clear();
      _repsRight.clear();
      _isUnilateral = false;
    });
  }

  String get _initialWeight =>
      widget.set.weightKg == 0 ? '' : WorkoutFormat.weight(widget.set.weightKg);

  @override
  void dispose() {
    _weight.dispose();
    _reps.dispose();
    _repsLeft.dispose();
    _repsRight.dispose();
    _rir.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm(
    {'weightKg', 'reps', 'repsLeft', 'repsRight', 'rir', 'setType'},
    () async {
      final updated = await widget.service.updateSet(
        widget.workoutId,
        widget.exercise.id,
        widget.set.id,
        setType: _isWarmUp ? SetTypes.warmUp : SetTypes.normal,
        weightKg: WorkoutValidators.parseWeight(_weight.text) ?? 0,
        reps: _isUnilateral ? null : _number(_reps),
        isUnilateral: _isUnilateral,
        repsLeft: _isUnilateral ? _number(_repsLeft) : null,
        repsRight: _isUnilateral ? _number(_repsRight) : null,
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

  Widget _buildRepsField(
    TextEditingController controller,
    String label,
    String field,
    String? Function(int?) validate,
  ) => Padding(
    key: ValueKey(field),
    padding: const EdgeInsets.only(bottom: 16),
    child: TextFormField(
      controller: controller,
      keyboardType: TextInputType.number,
      inputFormatters: [FilteringTextInputFormatter.digitsOnly],
      decoration: InputDecoration(
        labelText: label,
        helperText: 'Cijeli broj od 1 do 100.',
        errorMaxLines: 3,
      ),
      validator: (value) =>
          serverError(field) ?? validate(int.tryParse(value?.trim() ?? '')),
    ),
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
        SwitchListTile(
          contentPadding: EdgeInsets.zero,
          title: const Text('Unilateralna serija'),
          subtitle: const Text(
            'Ponavljanja se upisuju posebno za lijevu i desnu stranu.',
          ),
          value: _isUnilateral,
          onChanged: isSending ? null : _setUnilateral,
        ),
        if (_isUnilateral) ...[
          _buildRepsField(
            _repsLeft,
            'Ponavljanja lijevo',
            'repsLeft',
            WorkoutValidators.repsLeft,
          ),
          _buildRepsField(
            _repsRight,
            'Ponavljanja desno',
            'repsRight',
            WorkoutValidators.repsRight,
          ),
        ] else
          _buildRepsField(_reps, 'Ponavljanja', 'reps', WorkoutValidators.reps),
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
