import 'package:material_ui/material_ui.dart';

import '../api/api_exception.dart';
import 'disabled_with_reason_button.dart';

/// Sending a form whose input the server validates too: server messages go
/// under their fields, anything else above the button.
mixin ServerForm<T extends StatefulWidget> on State<T> {
  final formKey = GlobalKey<FormState>();

  bool _isSending = false;
  String? _formError;
  Map<String, List<String>> _fieldErrors = const {};

  bool get isSending => _isSending;

  String? get formError => _formError;

  String? serverError(String field) => _fieldErrors[field]?.join(' ');

  /// Drops the message of a field whose value was replaced.
  void clearServerError(String field) {
    if (_fieldErrors.containsKey(field)) {
      setState(() => _fieldErrors = {..._fieldErrors}..remove(field));
    }
  }

  /// Validates and, when the input is valid, runs [send]. [shownFields] are
  /// the server's names of the fields this form displays.
  Future<void> submitForm(
    Set<String> shownFields,
    Future<void> Function() send,
  ) async {
    if (_isSending) {
      return;
    }
    final hadFieldErrors = _fieldErrors.isNotEmpty;
    setState(() {
      _formError = null;
      _fieldErrors = const {};
    });
    // A field keeps its forced server error until it is rebuilt, and would
    // fail validation until then.
    if (hadFieldErrors) {
      await WidgetsBinding.instance.endOfFrame;
      if (!mounted || _isSending) {
        return;
      }
    }
    if (!_validateAndReveal()) {
      return;
    }

    setState(() => _isSending = true);
    try {
      await send();
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      final isShownUnderField = error.fieldErrors.keys.any(
        shownFields.contains,
      );
      setState(() {
        _fieldErrors = error.fieldErrors;
        _formError = isShownUnderField ? null : error.message;
      });
      if (isShownUnderField) {
        await WidgetsBinding.instance.endOfFrame;
        if (mounted) {
          _validateAndReveal();
        }
      }
    } finally {
      if (mounted) {
        setState(() => _isSending = false);
      }
    }
  }

  /// Scrolls to the first invalid field, which a long form may have off screen.
  bool _validateAndReveal() {
    final invalid = formKey.currentState!.validateGranularly();
    if (invalid.isEmpty) {
      return true;
    }
    Scrollable.ensureVisible(
      invalid.first.context,
      duration: const Duration(milliseconds: 200),
      alignment: 0.1,
    );
    return false;
  }
}

/// The button of a [ServerForm] with the message that belongs to no field.
class SubmitButton extends StatelessWidget {
  const SubmitButton({
    super.key,
    required this.label,
    required this.onPressed,
    required this.isSending,
    required this.sendingReason,
    this.error,
    this.disabledReason,
  });

  final String label;
  final VoidCallback onPressed;
  final bool isSending;
  final String sendingReason;
  final String? error;

  /// Why there is nothing to send, shown with the disabled button.
  final String? disabledReason;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final message = error;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (message != null) ...[
          Text(
            message,
            style: theme.textTheme.bodyMedium?.copyWith(
              color: theme.colorScheme.error,
            ),
          ),
          const SizedBox(height: 16),
        ],
        DisabledWithReasonButton(
          onPressed: onPressed,
          disabledReason: isSending ? sendingReason : disabledReason,
          child: isSending
              ? const SizedBox.square(
                  dimension: 20,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : Text(label),
        ),
      ],
    );
  }
}
