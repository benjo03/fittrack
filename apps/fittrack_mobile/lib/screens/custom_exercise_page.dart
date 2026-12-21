import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// A client's own exercise, visible only to them. The page closes with the
/// created exercise.
class CustomExercisePage extends StatefulWidget {
  const CustomExercisePage({
    super.key,
    required this.service,
    required this.muscleGroups,
    required this.equipmentTypes,
  });

  final ExerciseService service;
  final List<ReferenceOption> muscleGroups;
  final List<ReferenceOption> equipmentTypes;

  @override
  State<CustomExercisePage> createState() => _CustomExercisePageState();
}

class _CustomExercisePageState extends State<CustomExercisePage>
    with ServerForm {
  static const _sendingReason = 'Vježba se snima.';

  final _name = TextEditingController();
  final _description = TextEditingController();
  int? _muscleGroupId;
  int? _equipmentTypeId;

  bool get _isDirty =>
      _name.text.isNotEmpty ||
      _description.text.isNotEmpty ||
      _muscleGroupId != null ||
      _equipmentTypeId != null;

  @override
  void dispose() {
    _name.dispose();
    _description.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm(
    {'name', 'muscleGroupId', 'equipmentTypeId', 'description'},
    () async {
      final description = _description.text.trim();
      final created = await widget.service.createCustom(
        name: _name.text.trim(),
        muscleGroupId: _muscleGroupId!,
        equipmentTypeId: _equipmentTypeId!,
        description: description.isEmpty ? null : description,
      );
      if (!mounted) {
        return;
      }
      ScaffoldMessenger.of(context)
        ..hideCurrentSnackBar()
        ..showSnackBar(
          SnackBar(
            content: Text('Vlastita vježba "${created.name}" je dodana.'),
          ),
        );
      Navigator.of(context).pop(created);
    },
  );

  Widget _dropdown({
    required String label,
    required List<ReferenceOption> options,
    required int? value,
    required ValueChanged<int?> onChanged,
    required FormFieldValidator<int> validator,
    required String? serverMessage,
  }) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 16),
      child: DropdownButtonFormField<int>(
        initialValue: value,
        isExpanded: true,
        decoration: InputDecoration(labelText: label, errorMaxLines: 3),
        items: [
          for (final option in options)
            DropdownMenuItem(value: option.id, child: Text(option.name)),
        ],
        onChanged: onChanged,
        validator: (selected) => serverMessage ?? validator(selected),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: 'Nova vlastita vježba',
      formKey: formKey,
      isDirty: _isDirty,
      blockedReason: isSending ? _sendingReason : null,
      onChanged: () => setState(() {}),
      children: [
        Padding(
          padding: const EdgeInsets.only(bottom: 16),
          child: TextFormField(
            controller: _name,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(
              labelText: 'Naziv',
              helperText:
                  '${ExerciseValidators.nameMinLength} do '
                  '${ExerciseValidators.nameMaxLength} znakova.',
              errorMaxLines: 3,
            ),
            validator: (value) =>
                serverError('name') ?? ExerciseValidators.name(value),
          ),
        ),
        _dropdown(
          label: 'Mišićna grupa',
          options: widget.muscleGroups,
          value: _muscleGroupId,
          onChanged: (value) => setState(() => _muscleGroupId = value),
          validator: ExerciseValidators.muscleGroup,
          serverMessage: serverError('muscleGroupId'),
        ),
        _dropdown(
          label: 'Vrsta opreme',
          options: widget.equipmentTypes,
          value: _equipmentTypeId,
          onChanged: (value) => setState(() => _equipmentTypeId = value),
          validator: ExerciseValidators.equipmentType,
          serverMessage: serverError('equipmentTypeId'),
        ),
        Padding(
          padding: const EdgeInsets.only(bottom: 24),
          child: TextFormField(
            controller: _description,
            minLines: 2,
            maxLines: 5,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(
              labelText: 'Opis (nije obavezan)',
              helperText:
                  'Najviše ${ExerciseValidators.descriptionMaxLength} znakova.',
              errorMaxLines: 3,
            ),
            validator: (value) =>
                serverError('description') ??
                ExerciseValidators.description(value),
          ),
        ),
        SubmitButton(
          label: 'Dodaj vježbu',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
