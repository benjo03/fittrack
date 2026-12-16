import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';
import 'new_password_screen.dart';

/// First step of a password reset: asking for a code by e-mail.
class ForgotPasswordScreen extends StatefulWidget {
  const ForgotPasswordScreen({super.key, required this.accounts});

  final AccountService accounts;

  @override
  State<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends State<ForgotPasswordScreen>
    with ServerForm {
  static const _sendingReason = 'Slanje je u toku.';

  final _email = TextEditingController();

  bool _isDirty = false;

  @override
  void dispose() {
    _email.dispose();
    super.dispose();
  }

  void _onChanged() {
    final isDirty = _email.text.isNotEmpty;
    if (isDirty != _isDirty) {
      setState(() => _isDirty = isDirty);
    }
  }

  Future<void> _submit() => submitForm(const {'email'}, () async {
    final email = _email.text.trim();
    final answer = await widget.accounts.requestPasswordCode(email);
    if (!mounted) {
      return;
    }
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (context) => NewPasswordScreen(
          accounts: widget.accounts,
          email: email,
          answer: answer,
        ),
      ),
    );
  });

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: 'Zaboravljena lozinka',
      formKey: formKey,
      isDirty: _isDirty,
      onChanged: _onChanged,
      blockedReason: isSending ? _sendingReason : null,
      children: [
        const Text('Unesite e-mail naloga da biste dobili kod.'),
        const SizedBox(height: 16),
        TextFormField(
          controller: _email,
          decoration: const InputDecoration(
            labelText: 'E-mail',
            errorMaxLines: 3,
          ),
          validator: Validators.email,
          forceErrorText: serverError('email'),
          keyboardType: TextInputType.emailAddress,
          autocorrect: false,
          enableSuggestions: false,
          onFieldSubmitted: (_) => _submit(),
        ),
        const SizedBox(height: 24),
        SubmitButton(
          label: 'Pošalji kod',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
