import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'forgot_password_screen.dart';
import 'register_choice_screen.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.session, required this.accounts});

  final SessionController session;
  final AccountService accounts;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> with ServerForm {
  final _username = TextEditingController();
  final _password = TextEditingController();

  @override
  void dispose() {
    _username.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() => submitForm(const {
    'username',
    'password',
  }, () => widget.session.login(_username.text, _password.text));

  void _open(Widget screen) {
    Navigator.of(context)
        .push(MaterialPageRoute<void>(builder: (context) => screen));
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Form(
              key: formKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(
                    'FitTrack',
                    textAlign: TextAlign.center,
                    style: theme.textTheme.displaySmall,
                  ),
                  const SizedBox(height: 8),
                  Text(
                    'Prijava',
                    textAlign: TextAlign.center,
                    style: theme.textTheme.titleMedium,
                  ),
                  const SizedBox(height: 32),
                  TextFormField(
                    controller: _username,
                    decoration: const InputDecoration(
                      labelText: 'Korisničko ime',
                      errorMaxLines: 3,
                    ),
                    validator: Validators.username,
                    forceErrorText: serverError('username'),
                    autocorrect: false,
                    enableSuggestions: false,
                    textInputAction: TextInputAction.next,
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _password,
                    obscureText: true,
                    decoration: const InputDecoration(
                      labelText: 'Lozinka',
                      errorMaxLines: 3,
                    ),
                    validator: Validators.loginPassword,
                    forceErrorText: serverError('password'),
                    onFieldSubmitted: (_) => _submit(),
                  ),
                  const SizedBox(height: 24),
                  SubmitButton(
                    label: 'Prijavi se',
                    onPressed: _submit,
                    isSending: isSending,
                    sendingReason: 'Prijava je u toku.',
                    error: formError,
                  ),
                  const SizedBox(height: 16),
                  TextButton(
                    onPressed: () =>
                        _open(ForgotPasswordScreen(accounts: widget.accounts)),
                    child: const Text('Zaboravili ste lozinku?'),
                  ),
                  TextButton(
                    onPressed: () => _open(
                      RegisterChoiceScreen(
                        session: widget.session,
                        accounts: widget.accounts,
                      ),
                    ),
                    child: const Text('Registrujte se'),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
