import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Asks the admin for the reason of a rejection and sends it through [onReject].
/// Returns true when the trainer was rejected; closing the dialog returns false.
Future<bool> showRejectReasonDialog(
  BuildContext context, {
  required String trainerName,
  required Future<void> Function(String reason) onReject,
}) async {
  final rejected = await showDialog<bool>(
    context: context,
    barrierDismissible: false,
    builder: (_) =>
        _RejectReasonDialog(trainerName: trainerName, onReject: onReject),
  );
  return rejected ?? false;
}

class _RejectReasonDialog extends StatefulWidget {
  const _RejectReasonDialog({
    required this.trainerName,
    required this.onReject,
  });

  final String trainerName;
  final Future<void> Function(String reason) onReject;

  @override
  State<_RejectReasonDialog> createState() => _RejectReasonDialogState();
}

class _RejectReasonDialogState extends State<_RejectReasonDialog>
    with ServerForm {
  static const _dialogWidth = 480.0;

  final _reason = TextEditingController();

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm({'reason'}, () async {
    await widget.onReject(_reason.text.trim());
    if (mounted) {
      Navigator.of(context).pop(true);
    }
  });

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Row(
        children: [
          Expanded(child: Text('Odbijanje trenera ${widget.trainerName}')),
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
        child: Form(
          key: formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              const Text('Razlog se šalje treneru e-mailom i čuva uz odluku.'),
              const SizedBox(height: 16),
              TextFormField(
                controller: _reason,
                autofocus: true,
                minLines: 3,
                maxLines: 6,
                decoration: const InputDecoration(
                  labelText: 'Razlog odbijanja',
                  helperText:
                      'Obavezno, najviše ${Validators.rejectionReasonMaxLength} znakova.',
                  alignLabelWithHint: true,
                ),
                validator: Validators.rejectionReason,
                forceErrorText: serverError('reason'),
              ),
              if (formError != null) ...[
                const SizedBox(height: 12),
                Text(
                  formError!,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              ],
            ],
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
          child: const Text('Odbij zahtjev'),
        ),
      ],
    );
  }
}
