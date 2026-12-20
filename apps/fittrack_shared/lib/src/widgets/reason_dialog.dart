import 'package:material_ui/material_ui.dart';

import '../validation/validators.dart';
import 'disabled_with_reason_button.dart';
import 'server_form.dart';

/// Asks for the reason of a reject or a cancel and sends it through [onSubmit].
/// The text of [intro] says what happens next (for example a refund).
/// Returns true when the action was done; closing the dialog returns false.
Future<bool> showReasonDialog(
  BuildContext context, {
  required String title,
  required String intro,
  required String submitLabel,
  required Future<void> Function(String reason) onSubmit,
}) async {
  final done = await showDialog<bool>(
    context: context,
    barrierDismissible: false,
    builder: (_) => _ReasonDialog(
      title: title,
      intro: intro,
      submitLabel: submitLabel,
      onSubmit: onSubmit,
    ),
  );
  return done ?? false;
}

class _ReasonDialog extends StatefulWidget {
  const _ReasonDialog({
    required this.title,
    required this.intro,
    required this.submitLabel,
    required this.onSubmit,
  });

  final String title;
  final String intro;
  final String submitLabel;
  final Future<void> Function(String reason) onSubmit;

  @override
  State<_ReasonDialog> createState() => _ReasonDialogState();
}

class _ReasonDialogState extends State<_ReasonDialog> with ServerForm {
  static const _dialogWidth = 480.0;

  final _reason = TextEditingController();

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm({'reason'}, () async {
    await widget.onSubmit(_reason.text.trim());
    if (mounted) {
      Navigator.of(context).pop(true);
    }
  });

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Row(
        children: [
          Expanded(child: Text(widget.title)),
          IconButton(
            icon: const Icon(Icons.close),
            tooltip: isSending ? 'Slanje je u toku.' : 'Zatvori',
            onPressed: isSending
                ? null
                : () => Navigator.of(context).pop(false),
          ),
        ],
      ),
      content: SizedBox(
        width: _dialogWidth,
        child: SingleChildScrollView(
          child: Form(
            key: formKey,
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(widget.intro),
                const SizedBox(height: 16),
                TextFormField(
                  controller: _reason,
                  autofocus: true,
                  minLines: 3,
                  maxLines: 6,
                  decoration: const InputDecoration(
                    labelText: 'Razlog',
                    helperText:
                        'Obavezno, najviše ${Validators.reasonMaxLength} znakova.',
                    alignLabelWithHint: true,
                  ),
                  validator: Validators.reason,
                  forceErrorText: serverError('reason'),
                ),
                if (formError != null) ...[
                  const SizedBox(height: 12),
                  Text(
                    formError!,
                    style: TextStyle(
                      color: Theme.of(context).colorScheme.error,
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      ),
      actions: [
        TextButton(
          onPressed: isSending ? null : () => Navigator.of(context).pop(false),
          child: const Text('Odustani'),
        ),
        DisabledWithReasonButton(
          onPressed: _submit,
          disabledReason: isSending ? 'Slanje je u toku.' : null,
          child: Text(widget.submitLabel),
        ),
      ],
    );
  }
}
