import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// Asks for one to five stars and an optional comment and sends them through
/// [onSubmit] after a confirmation, because a rating cannot be changed.
/// Returns true when it was sent; closing the dialog returns false.
Future<bool> showReviewDialog(
  BuildContext context, {
  required String trainerName,
  required Future<void> Function(int rating, String? comment) onSubmit,
}) async {
  final done = await showDialog<bool>(
    context: context,
    barrierDismissible: false,
    builder: (_) => _ReviewDialog(trainerName: trainerName, onSubmit: onSubmit),
  );
  return done ?? false;
}

class _ReviewDialog extends StatefulWidget {
  const _ReviewDialog({required this.trainerName, required this.onSubmit});

  final String trainerName;
  final Future<void> Function(int rating, String? comment) onSubmit;

  @override
  State<_ReviewDialog> createState() => _ReviewDialogState();
}

class _ReviewDialogState extends State<_ReviewDialog> with ServerForm {
  static const _dialogWidth = 480.0;

  final _comment = TextEditingController();
  int? _rating;

  bool get _isFilled => _rating != null || _comment.text.trim().isNotEmpty;

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm({'rating', 'comment'}, () async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Slanje ocjene',
      message: 'Ocjenu kasnije nije moguće izmijeniti. Poslati?',
      confirmLabel: 'Pošalji',
    );
    if (!confirmed || !mounted) {
      return;
    }
    final comment = _comment.text.trim();
    await widget.onSubmit(_rating!, comment.isEmpty ? null : comment);
    if (mounted) {
      Navigator.of(context).pop(true);
    }
  });

  /// Called when closing was stopped because something was entered.
  Future<void> _discard(bool didPop, Object? _) async {
    if (didPop || isSending) {
      return;
    }
    final confirmed = await showConfirmDialog(
      context,
      title: 'Odbacivanje ocjene',
      message: 'Odbaciti ocjenu?',
      confirmLabel: 'Odbaci',
    );
    if (confirmed && mounted) {
      Navigator.of(context).pop(false);
    }
  }

  void _close() => Navigator.of(context).maybePop(false);

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return PopScope<bool>(
      canPop: !isSending && !_isFilled,
      onPopInvokedWithResult: _discard,
      child: AlertDialog(
        title: Row(
          children: [
            const Expanded(child: Text('Ocijeni trenera')),
            IconButton(
              icon: const Icon(Icons.close),
              tooltip: isSending ? 'Slanje je u toku.' : 'Zatvori',
              onPressed: isSending ? null : _close,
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
                  Text('Trener: ${widget.trainerName}'),
                  const SizedBox(height: 8),
                  _buildStars(theme),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _comment,
                    minLines: 3,
                    maxLines: 6,
                    decoration: const InputDecoration(
                      labelText: 'Komentar',
                      helperText:
                          'Nije obavezno, najviše '
                          '${Validators.commentMaxLength} znakova.',
                      alignLabelWithHint: true,
                    ),
                    validator: Validators.reviewComment,
                    forceErrorText: serverError('comment'),
                    onChanged: (_) => setState(() {}),
                  ),
                  if (formError != null) ...[
                    const SizedBox(height: 12),
                    Text(
                      formError!,
                      style: TextStyle(color: theme.colorScheme.error),
                    ),
                  ],
                ],
              ),
            ),
          ),
        ),
        actions: [
          TextButton(
            onPressed: isSending ? null : _close,
            child: const Text('Odustani'),
          ),
          DisabledWithReasonButton(
            onPressed: _submit,
            disabledReason: isSending ? 'Slanje je u toku.' : null,
            child: const Text('Pošalji ocjenu'),
          ),
        ],
      ),
    );
  }

  Widget _buildStars(ThemeData theme) => FormField<int>(
    validator: Validators.rating,
    forceErrorText: serverError('rating'),
    builder: (field) => Column(
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            for (
              var stars = Validators.ratingMin;
              stars <= Validators.ratingMax;
              stars++
            )
              IconButton(
                tooltip: 'Ocjena $stars od ${Validators.ratingMax}',
                isSelected: stars <= (_rating ?? 0),
                icon: const Icon(Icons.star_border),
                selectedIcon: Icon(
                  Icons.star,
                  color: theme.colorScheme.tertiary,
                ),
                onPressed: isSending
                    ? null
                    : () {
                        setState(() => _rating = stars);
                        field.didChange(stars);
                      },
              ),
          ],
        ),
        if (field.errorText != null)
          Text(
            field.errorText!,
            style: theme.textTheme.bodySmall?.copyWith(
              color: theme.colorScheme.error,
            ),
          ),
      ],
    ),
  );
}
