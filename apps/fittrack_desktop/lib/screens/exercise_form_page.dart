import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'image_picker.dart';

/// Add or edit one exercise, with its image. Closes with the saved exercise.
/// The page is only opened when both dropdowns have something to choose from.
class ExerciseFormPage extends StatefulWidget {
  const ExerciseFormPage({
    super.key,
    required this.service,
    required this.muscleGroups,
    required this.equipmentTypes,
    required this.pickImage,
    this.exercise,
  });

  final ExerciseService service;
  final List<ReferenceOption> muscleGroups;
  final List<ReferenceOption> equipmentTypes;
  final ImagePicker pickImage;

  /// The exercise to edit; null adds a new one.
  final Exercise? exercise;

  @override
  State<ExerciseFormPage> createState() => _ExerciseFormPageState();
}

class _ExerciseFormPageState extends State<ExerciseFormPage> with ServerForm {
  static const _formWidth = 640.0;

  /// The image preview takes at most half of the form width.
  static const _previewShare = 0.5;

  static const _shownFields = {
    'name',
    'muscleGroupId',
    'equipmentTypeId',
    'description',
    'file',
  };

  late final _name = TextEditingController(text: widget.exercise?.name);
  late final _description = TextEditingController(
    text: widget.exercise?.description,
  );
  late int? _muscleGroupId = widget.exercise?.muscleGroupId;
  late int? _equipmentTypeId = widget.exercise?.equipmentTypeId;

  PickedImage? _image;
  String? _pickerError;

  /// Set once the exercise exists on the server, so a retry after a failed
  /// image upload changes it instead of adding a second one.
  int? _savedId;

  @override
  void dispose() {
    _name.dispose();
    _description.dispose();
    super.dispose();
  }

  Future<void> _chooseImage() async {
    try {
      final picked = await widget.pickImage();
      if (picked != null && mounted) {
        setState(() {
          _image = picked;
          _pickerError = null;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _pickerError = error.message);
      }
    }
  }

  Future<void> _submit() => submitForm(_shownFields, () async {
    final description = _description.text.trim();
    final id = _savedId ?? widget.exercise?.id;
    var saved = id == null
        ? await widget.service.create(
            name: _name.text.trim(),
            muscleGroupId: _muscleGroupId!,
            equipmentTypeId: _equipmentTypeId!,
            description: description.isEmpty ? null : description,
          )
        : await widget.service.update(
            id,
            name: _name.text.trim(),
            muscleGroupId: _muscleGroupId!,
            equipmentTypeId: _equipmentTypeId!,
            description: description.isEmpty ? null : description,
          );
    _savedId = saved.id;

    final image = _image;
    if (image != null) {
      saved = await widget.service.uploadImage(
        saved.id,
        fileName: image.name,
        bytes: image.bytes,
      );
    }
    if (mounted) {
      Navigator.of(context).pop(saved);
    }
  });

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final exercise = widget.exercise;
    final fileError = _pickerError ?? serverError('file');

    return Scaffold(
      appBar: PageAppBar(
        title: exercise == null ? 'Nova vježba' : 'Izmjena vježbe',
        blockedReason: isSending ? 'Spremanje je u toku.' : null,
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: _formWidth),
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Form(
              key: formKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  TextFormField(
                    controller: _name,
                    autofocus: true,
                    decoration: const InputDecoration(labelText: 'Naziv'),
                    validator: ExerciseValidators.name,
                    forceErrorText: serverError('name'),
                  ),
                  const SizedBox(height: 16),
                  _buildDropdown(
                    label: 'Mišićna grupa',
                    options: widget.muscleGroups,
                    selected: _muscleGroupId,
                    validator: ExerciseValidators.muscleGroup,
                    serverField: 'muscleGroupId',
                    onChanged: (value) => _muscleGroupId = value,
                  ),
                  const SizedBox(height: 16),
                  _buildDropdown(
                    label: 'Oprema',
                    options: widget.equipmentTypes,
                    selected: _equipmentTypeId,
                    validator: ExerciseValidators.equipmentType,
                    serverField: 'equipmentTypeId',
                    onChanged: (value) => _equipmentTypeId = value,
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _description,
                    minLines: 3,
                    maxLines: 6,
                    decoration: const InputDecoration(
                      labelText: 'Opis (nije obavezan)',
                      alignLabelWithHint: true,
                    ),
                    validator: ExerciseValidators.description,
                    forceErrorText: serverError('description'),
                  ),
                  const SizedBox(height: 24),
                  Text('Slika', style: theme.textTheme.titleSmall),
                  const SizedBox(height: 8),
                  _buildImageSection(theme, fileError),
                  const SizedBox(height: 24),
                  SubmitButton(
                    label: 'Sačuvaj',
                    onPressed: _submit,
                    isSending: isSending,
                    sendingReason: 'Spremanje je u toku.',
                    error: formError,
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildDropdown({
    required String label,
    required List<ReferenceOption> options,
    required int? selected,
    required String? Function(int?) validator,
    required String serverField,
    required ValueChanged<int?> onChanged,
  }) => DropdownButtonFormField<int>(
    initialValue: selected,
    isExpanded: true,
    decoration: InputDecoration(labelText: label),
    items: [
      for (final option in options)
        DropdownMenuItem<int>(value: option.id, child: Text(option.name)),
    ],
    validator: validator,
    forceErrorText: serverError(serverField),
    onChanged: onChanged,
  );

  Widget _buildImageSection(ThemeData theme, String? fileError) {
    final image = _image;
    final current = widget.exercise?.imageUrl;

    return LayoutBuilder(
      builder: (context, constraints) {
        final previewSize = constraints.maxWidth * _previewShare;
        final pixelRatio = MediaQuery.devicePixelRatioOf(context);

        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (image != null)
              ClipRRect(
                borderRadius: BorderRadius.circular(8),
                child: Image.memory(
                  image.bytes,
                  key: const ValueKey('picked-image'),
                  width: previewSize,
                  height: previewSize,
                  fit: BoxFit.cover,
                  cacheWidth: (previewSize * pixelRatio).round(),
                  errorBuilder: (_, _, _) => SizedBox.square(
                    dimension: previewSize,
                    child: const Center(child: Icon(Icons.broken_image)),
                  ),
                ),
              )
            else if (current != null)
              ExerciseImage(
                service: widget.service,
                imageUrl: current,
                size: previewSize,
              ),
            if (image != null || current != null) const SizedBox(height: 12),
            Row(
              children: [
                OutlinedButton.icon(
                  onPressed: isSending ? null : _chooseImage,
                  icon: const Icon(Icons.image_outlined),
                  label: Text(
                    image != null || current != null
                        ? 'Promijeni sliku'
                        : 'Odaberi sliku',
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    image?.name ?? 'PNG, JPEG ili WebP.',
                    overflow: TextOverflow.ellipsis,
                    style: theme.textTheme.bodySmall,
                  ),
                ),
              ],
            ),
            if (fileError != null)
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Text(
                  fileError,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.error,
                  ),
                ),
              ),
          ],
        );
      },
    );
  }
}
