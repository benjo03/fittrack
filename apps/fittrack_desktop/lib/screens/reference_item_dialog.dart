import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'reference_data_labels.dart';

/// Add or edit one reference item. Closes with the saved item, or with null
/// when it is cancelled.
class ReferenceItemDialog extends StatefulWidget {
  const ReferenceItemDialog({
    super.key,
    required this.service,
    required this.labels,
    this.item,
  });

  final ReferenceDataService service;
  final ReferenceDataLabels labels;

  /// The item to edit; null adds a new one.
  final ReferenceItem? item;

  @override
  State<ReferenceItemDialog> createState() => _ReferenceItemDialogState();
}

class _ReferenceItemDialogState extends State<ReferenceItemDialog>
    with ServerForm {
  static const _formWidth = 400.0;

  late final _name = TextEditingController(text: widget.item?.name);

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm(const {'name'}, () async {
    final name = _name.text.trim();
    final item = widget.item;
    final saved = item == null
        ? await widget.service.create(name)
        : await widget.service.update(item.id, name);
    if (mounted) {
      Navigator.of(context).pop(saved);
    }
  });

  @override
  Widget build(BuildContext context) {
    final labels = widget.labels;

    return AlertDialog(
      title: Row(
        children: [
          Expanded(
            child: Text(
              widget.item == null ? labels.newTitle : labels.editTitle,
            ),
          ),
          IconButton(
            icon: const Icon(Icons.close),
            tooltip: isSending ? 'Spremanje je u toku.' : 'Zatvori',
            onPressed: isSending ? null : () => Navigator.of(context).pop(),
          ),
        ],
      ),
      content: SizedBox(
        width: _formWidth,
        child: Form(
          key: formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              TextFormField(
                controller: _name,
                autofocus: true,
                decoration: const InputDecoration(labelText: 'Naziv'),
                validator: Validators.referenceName,
                forceErrorText: serverError('name'),
                onFieldSubmitted: (_) => _submit(),
              ),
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
      actions: [
        TextButton(
          onPressed: isSending ? null : () => Navigator.of(context).pop(),
          child: const Text('Otkaži'),
        ),
      ],
    );
  }
}
