import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// A scrolling page with a form, opened on top of another one. While [isDirty],
/// leaving it needs a confirmation. While [blockedReason] is set, the form is
/// being sent and the page cannot be left at all.
class FormPage extends StatelessWidget {
  const FormPage({
    super.key,
    required this.title,
    required this.formKey,
    required this.children,
    required this.blockedReason,
    this.isDirty = false,
    this.onChanged,
  });

  final String title;
  final GlobalKey<FormState> formKey;
  final List<Widget> children;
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
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Form(
              key: formKey,
              onChanged: onChanged,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: children,
              ),
            ),
          ),
        ),
      ),
    );
  }
}
