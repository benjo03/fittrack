import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Registration of a client or, with a biography on top, of a trainer.
class RegisterScreen extends StatefulWidget {
  const RegisterScreen({
    super.key,
    required this.session,
    required this.accounts,
    required this.isTrainer,
  });

  final SessionController session;
  final AccountService accounts;
  final bool isTrainer;

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> with ServerForm {
  final _username = TextEditingController();
  final _firstName = TextEditingController();
  final _lastName = TextEditingController();
  final _email = TextEditingController();
  final _phone = TextEditingController();
  final _password = TextEditingController();
  final _confirmPassword = TextEditingController();
  final _bio = TextEditingController();

  static const _sendingReason = 'Registracija je u toku.';

  bool _isDirty = false;

  List<TextEditingController> get _controllers => [
    _username,
    _firstName,
    _lastName,
    _email,
    _phone,
    _password,
    _confirmPassword,
    _bio,
  ];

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
    {
      'username',
      'firstName',
      'lastName',
      'email',
      'phoneNumber',
      'password',
      'confirmPassword',
      if (widget.isTrainer) 'bio',
    },
    () {
      final phone = _phone.text.trim();
      final registration = Registration(
        username: _username.text.trim(),
        email: _email.text.trim(),
        password: _password.text,
        confirmPassword: _confirmPassword.text,
        firstName: _firstName.text.trim(),
        lastName: _lastName.text.trim(),
        phoneNumber: phone.isEmpty ? null : phone,
      );
      return widget.session.register(
        () => widget.isTrainer
            ? widget.accounts.registerTrainer(
                registration,
                bio: _bio.text.trim(),
              )
            : widget.accounts.registerClient(registration),
      );
    },
  );

  Widget _field(
    TextEditingController controller, {
    required String label,
    required String name,
    required FormFieldValidator<String> validator,
    TextInputType? keyboardType,
    TextCapitalization capitalization = TextCapitalization.none,
    bool isPassword = false,
    bool isFreeText = true,
    int maxLines = 1,
    String? helperText,
  }) {
    return Padding(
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
        keyboardType: keyboardType,
        textCapitalization: capitalization,
        textInputAction: maxLines == 1 ? TextInputAction.next : null,
        obscureText: isPassword,
        autocorrect: !isPassword && isFreeText,
        enableSuggestions: !isPassword && isFreeText,
        maxLines: maxLines,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: widget.isTrainer
          ? 'Registracija trenera'
          : 'Registracija klijenta',
      formKey: formKey,
      blockedReason: isSending ? _sendingReason : null,
      isDirty: _isDirty,
      onChanged: _onChanged,
      children: [
        _field(
          _username,
          label: 'Korisničko ime',
          name: 'username',
          validator: Validators.newUsername,
          isFreeText: false,
        ),
        _field(
          _firstName,
          label: 'Ime',
          name: 'firstName',
          validator: Validators.personName,
          capitalization: TextCapitalization.words,
        ),
        _field(
          _lastName,
          label: 'Prezime',
          name: 'lastName',
          validator: Validators.personName,
          capitalization: TextCapitalization.words,
        ),
        _field(
          _email,
          label: 'E-mail',
          name: 'email',
          validator: Validators.email,
          keyboardType: TextInputType.emailAddress,
          isFreeText: false,
        ),
        _field(
          _phone,
          label: 'Telefon (nije obavezno)',
          name: 'phoneNumber',
          validator: Validators.phone,
          keyboardType: TextInputType.phone,
        ),
        _field(
          _password,
          label: 'Lozinka',
          name: 'password',
          validator: Validators.newPassword,
          isPassword: true,
        ),
        _field(
          _confirmPassword,
          label: 'Potvrda lozinke',
          name: 'confirmPassword',
          validator: (value) =>
              Validators.confirmPassword(value, _password.text),
          isPassword: true,
        ),
        if (widget.isTrainer)
          _field(
            _bio,
            label: 'Biografija',
            name: 'bio',
            validator: Validators.bio,
            keyboardType: TextInputType.multiline,
            capitalization: TextCapitalization.sentences,
            maxLines: 5,
            helperText: 'Administrator na osnovu biografije verifikuje nalog.',
          ),
        const SizedBox(height: 8),
        SubmitButton(
          label: 'Registruj se',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
