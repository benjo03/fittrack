import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Changes the password. The server ends the other sessions of the account and
/// answers with a new token, which keeps this one signed in.
class ChangePasswordPage extends StatefulWidget {
  const ChangePasswordPage({
    super.key,
    required this.session,
    required this.profile,
  });

  final SessionController session;
  final ProfileService profile;

  @override
  State<ChangePasswordPage> createState() => _ChangePasswordPageState();
}

class _ChangePasswordPageState extends State<ChangePasswordPage>
    with ServerForm {
  static const _sendingReason = 'Lozinka se mijenja.';

  final _current = TextEditingController();
  final _new = TextEditingController();
  final _confirm = TextEditingController();

  bool _isDirty = false;

  List<TextEditingController> get _controllers => [_current, _new, _confirm];

  @override
  void dispose() {
    for (final controller in _controllers) {
      controller.dispose();
    }
    super.dispose();
  }

  void _onChanged() {
    final isDirty = _controllers.any(
      (controller) => controller.text.isNotEmpty,
    );
    if (isDirty != _isDirty) {
      setState(() => _isDirty = isDirty);
    }
  }

  Future<void> _submit() => submitForm(
    {'currentPassword', 'newPassword', 'confirmPassword'},
    () async {
      final navigator = Navigator.of(context);
      final messenger = ScaffoldMessenger.of(context);
      final response = await widget.profile.changePassword(
        currentPassword: _current.text,
        newPassword: _new.text,
        confirmPassword: _confirm.text,
      );
      await widget.session.adoptRenewedToken(response);
      if (widget.session.status != SessionStatus.signedIn) {
        return;
      }
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(
          const SnackBar(content: Text('Lozinka je promijenjena.')),
        );
      navigator.pop();
    },
  );

  Widget _field(
    TextEditingController controller, {
    required String label,
    required String name,
    required FormFieldValidator<String> validator,
    String? helperText,
  }) => Padding(
    padding: const EdgeInsets.only(bottom: 16),
    child: TextFormField(
      controller: controller,
      decoration: InputDecoration(
        labelText: label,
        helperText: helperText,
        helperMaxLines: 2,
        errorMaxLines: 3,
      ),
      validator: validator,
      forceErrorText: serverError(name),
      textInputAction: TextInputAction.next,
      obscureText: true,
      autocorrect: false,
      enableSuggestions: false,
    ),
  );

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: 'Izmijeni lozinku',
      formKey: formKey,
      blockedReason: isSending ? _sendingReason : null,
      isDirty: _isDirty,
      onChanged: _onChanged,
      children: [
        _field(
          _current,
          label: 'Trenutna lozinka',
          name: 'currentPassword',
          validator: Validators.loginPassword,
        ),
        _field(
          _new,
          label: 'Nova lozinka',
          name: 'newPassword',
          validator: Validators.newPassword,
          helperText: Validators.passwordMessage,
        ),
        _field(
          _confirm,
          label: 'Potvrda nove lozinke',
          name: 'confirmPassword',
          validator: (value) => Validators.confirmPassword(value, _new.text),
        ),
        const SizedBox(height: 8),
        SubmitButton(
          label: 'Izmijeni lozinku',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
