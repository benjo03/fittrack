import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Second step of a password reset: the code and the new password.
class NewPasswordScreen extends StatefulWidget {
  const NewPasswordScreen({
    super.key,
    required this.accounts,
    required this.email,
    required this.answer,
  });

  /// The server silently ignores a request made sooner than this.
  static const resendDelaySeconds = 60;

  static const changedMessage =
      'Lozinka je promijenjena. Prijavite se novom lozinkom.';

  final AccountService accounts;
  final String email;

  /// What the server said when the code was requested.
  final String answer;

  @override
  State<NewPasswordScreen> createState() => _NewPasswordScreenState();
}

class _NewPasswordScreenState extends State<NewPasswordScreen> with ServerForm {
  static const _sendingReason = 'Promjena je u toku.';

  final _code = TextEditingController();
  final _password = TextEditingController();
  final _confirmPassword = TextEditingController();

  Timer? _countdown;
  int _secondsLeft = 0;
  bool _isResending = false;
  bool _isDirty = false;

  @override
  void initState() {
    super.initState();
    _startCountdown();
  }

  @override
  void dispose() {
    _countdown?.cancel();
    _code.dispose();
    _password.dispose();
    _confirmPassword.dispose();
    super.dispose();
  }

  void _startCountdown() {
    _countdown?.cancel();
    _secondsLeft = NewPasswordScreen.resendDelaySeconds;
    _countdown = Timer.periodic(const Duration(seconds: 1), (timer) {
      setState(() => _secondsLeft--);
      if (_secondsLeft == 0) {
        timer.cancel();
      }
    });
  }

  void _onChanged() {
    final isDirty = [
      _code,
      _password,
      _confirmPassword,
    ].any((controller) => controller.text.isNotEmpty);
    if (isDirty != _isDirty) {
      setState(() => _isDirty = isDirty);
    }
  }

  void _show(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _resend() async {
    setState(() => _isResending = true);
    try {
      final answer = await widget.accounts.requestPasswordCode(widget.email);
      if (mounted) {
        _show(answer);
        _startCountdown();
      }
    } on ApiException catch (error) {
      if (mounted) {
        _show(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isResending = false);
      }
    }
  }

  Future<void> _submit() =>
      submitForm(const {'code', 'newPassword', 'confirmPassword'}, () async {
        await widget.accounts.resetPassword(
          email: widget.email,
          code: _code.text.trim(),
          newPassword: _password.text,
          confirmPassword: _confirmPassword.text,
        );
        if (!mounted) {
          return;
        }
        _show(NewPasswordScreen.changedMessage);
        Navigator.of(context).popUntil((route) => route.isFirst);
      });

  String? get _resendBlockedReason {
    if (_isResending) {
      return 'Slanje je u toku.';
    }
    return _secondsLeft > 0
        ? 'Novi kod možete zatražiti za $_secondsLeft s.'
        : null;
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final blockedReason = _resendBlockedReason;

    return FormPage(
      title: 'Nova lozinka',
      formKey: formKey,
      blockedReason: isSending ? _sendingReason : null,
      isDirty: _isDirty,
      onChanged: _onChanged,
      children: [
        Text(widget.answer),
        const SizedBox(height: 8),
        Text(widget.email, style: theme.textTheme.titleMedium),
        const SizedBox(height: 16),
        CodeInput(
          controller: _code,
          label: 'Kod',
          validator: Validators.resetCode,
          forceErrorText: serverError('code'),
          textInputAction: TextInputAction.next,
        ),
        const SizedBox(height: 16),
        TextFormField(
          controller: _password,
          obscureText: true,
          decoration: const InputDecoration(
            labelText: 'Nova lozinka',
            errorMaxLines: 3,
          ),
          validator: Validators.newPassword,
          forceErrorText: serverError('newPassword'),
          textInputAction: TextInputAction.next,
        ),
        const SizedBox(height: 16),
        TextFormField(
          controller: _confirmPassword,
          obscureText: true,
          decoration: const InputDecoration(labelText: 'Potvrda lozinke'),
          validator: (value) =>
              Validators.confirmPassword(value, _password.text),
          forceErrorText: serverError('confirmPassword'),
          onFieldSubmitted: (_) => _submit(),
        ),
        const SizedBox(height: 24),
        SubmitButton(
          label: 'Promijeni lozinku',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
        const SizedBox(height: 16),
        TextButton(
          onPressed: blockedReason == null ? _resend : null,
          child: const Text('Pošalji novi kod'),
        ),
        if (blockedReason != null)
          Text(
            blockedReason,
            textAlign: TextAlign.center,
            style: theme.textTheme.bodySmall,
          ),
      ],
    );
  }
}
