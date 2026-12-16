import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.session});

  final SessionController session;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  static const _formWidth = 360.0;

  final _formKey = GlobalKey<FormState>();
  final _username = TextEditingController();
  final _password = TextEditingController();

  bool _isSending = false;
  String? _error;
  Map<String, List<String>> _fieldErrors = const {};

  @override
  void dispose() {
    _username.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_isSending) {
      return;
    }
    final hadFieldErrors = _fieldErrors.isNotEmpty;
    setState(() {
      _error = null;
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
    if (!_formKey.currentState!.validate()) {
      return;
    }

    setState(() => _isSending = true);
    try {
      await widget.session.login(_username.text, _password.text);
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _fieldErrors = error.fieldErrors;
          final isShownUnderField =
              error.fieldErrors.containsKey('username') ||
              error.fieldErrors.containsKey('password');
          _error = isShownUnderField ? null : error.message;
        });
      }
    } finally {
      if (mounted) {
        setState(() => _isSending = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final error = _error;

    return Scaffold(
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: SizedBox(
            width: _formWidth,
            child: Form(
              key: _formKey,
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
                    'Prijava administratora',
                    textAlign: TextAlign.center,
                    style: theme.textTheme.titleMedium,
                  ),
                  const SizedBox(height: 32),
                  TextFormField(
                    controller: _username,
                    autofocus: true,
                    decoration: const InputDecoration(
                      labelText: 'Korisničko ime',
                    ),
                    validator: Validators.username,
                    forceErrorText: _fieldErrors['username']?.join(' '),
                    textInputAction: TextInputAction.next,
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _password,
                    obscureText: true,
                    decoration: const InputDecoration(labelText: 'Lozinka'),
                    validator: Validators.loginPassword,
                    forceErrorText: _fieldErrors['password']?.join(' '),
                    onFieldSubmitted: (_) => _submit(),
                  ),
                  if (error != null) ...[
                    const SizedBox(height: 16),
                    Text(
                      error,
                      style: theme.textTheme.bodyMedium?.copyWith(
                        color: theme.colorScheme.error,
                      ),
                    ),
                  ],
                  const SizedBox(height: 24),
                  DisabledWithReasonButton(
                    onPressed: _submit,
                    disabledReason: _isSending ? 'Prijava je u toku.' : null,
                    child: _isSending
                        ? const SizedBox.square(
                            dimension: 20,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Text('Prijavi se'),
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
