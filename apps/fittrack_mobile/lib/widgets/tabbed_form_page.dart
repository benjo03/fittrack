import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// A form page with tabs and a bottom bar that stays visible on every tab, so
/// the form can be sent from any of them. While [isDirty], leaving needs a
/// confirmation. While [blockedReason] is set, the form is being sent and the
/// page cannot be left at all.
class TabbedFormPage extends StatelessWidget {
  const TabbedFormPage({
    super.key,
    required this.title,
    required this.formKey,
    required this.tabBar,
    required this.body,
    required this.bottom,
    required this.blockedReason,
    this.isDirty = false,
    this.onChanged,
  });

  final String title;
  final GlobalKey<FormState> formKey;

  /// Null for a form that shows only one of its parts.
  final Widget? tabBar;
  final Widget body;
  final Widget bottom;
  final bool isDirty;
  final String? blockedReason;
  final VoidCallback? onChanged;

  Future<bool> _confirmDiscard(BuildContext context) async {
    if (!isDirty) {
      return true;
    }
    return showConfirmDialog(
      context,
      title: 'Odbacivanje',
      message: 'Odbaciti unesene podatke?',
      confirmLabel: 'Odbaci',
    );
  }

  @override
  Widget build(BuildContext context) {
    return PopScope(
      canPop: !isDirty && blockedReason == null,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop || blockedReason != null) {
          return;
        }
        final navigator = Navigator.of(context);
        if (await _confirmDiscard(context) && navigator.mounted) {
          navigator.pop();
        }
      },
      child: Scaffold(
        appBar: PageAppBar(
          title: title,
          confirmClose: () => _confirmDiscard(context),
          blockedReason: blockedReason,
        ),
        body: SafeArea(
          child: Column(
            children: [
              ?tabBar,
              Expanded(
                child: Form(key: formKey, onChanged: onChanged, child: body),
              ),
              Material(
                elevation: 2,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(24, 12, 24, 12),
                  child: bottom,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
