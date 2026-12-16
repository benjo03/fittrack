import 'package:material_ui/material_ui.dart';

/// A button that is disabled while [disabledReason] is set and shows it on hover.
class DisabledWithReasonButton extends StatelessWidget {
  const DisabledWithReasonButton({
    super.key,
    required this.onPressed,
    required this.child,
    this.disabledReason,
  });

  final VoidCallback onPressed;
  final Widget child;
  final String? disabledReason;

  @override
  Widget build(BuildContext context) {
    final reason = disabledReason;
    final button = FilledButton(
      onPressed: reason == null ? onPressed : null,
      child: child,
    );
    return reason == null ? button : Tooltip(message: reason, child: button);
  }
}
