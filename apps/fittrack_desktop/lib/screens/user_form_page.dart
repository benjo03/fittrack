import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'admin_labels.dart';

/// Edit the contact data of one user and, when the switch is on, set a new
/// password without asking for the old one. Closes with a message to show.
class UserFormPage extends StatefulWidget {
  const UserFormPage({
    super.key,
    required this.service,
    required this.user,
    required this.isOwnAccount,
  });

  final AdminUserService service;
  final AdminUser user;

  /// The admin is editing their own account.
  final bool isOwnAccount;

  @override
  State<UserFormPage> createState() => _UserFormPageState();
}

class _UserFormPageState extends State<UserFormPage> with ServerForm {
  static const _formWidth = 640.0;

  static const _shownFields = {
    'firstName',
    'lastName',
    'email',
    'phoneNumber',
    'bio',
    'newPassword',
    'confirmPassword',
  };

  late final _firstName = TextEditingController(text: widget.user.firstName);
  late final _lastName = TextEditingController(text: widget.user.lastName);
  late final _email = TextEditingController(text: widget.user.email);
  late final _phone = TextEditingController(text: widget.user.phoneNumber);
  late final _bio = TextEditingController(text: widget.user.bio);
  final _newPassword = TextEditingController();
  final _confirmPassword = TextEditingController();
  bool _changePassword = false;

  bool get _isTrainer => widget.user.role == AppRoles.trainer;

  @override
  void dispose() {
    _firstName.dispose();
    _lastName.dispose();
    _email.dispose();
    _phone.dispose();
    _bio.dispose();
    _newPassword.dispose();
    _confirmPassword.dispose();
    super.dispose();
  }

  String? _optional(TextEditingController controller) {
    final text = controller.text.trim();
    return text.isEmpty ? null : text;
  }

  Future<void> _submit() => submitForm(_shownFields, () async {
    final saved = await widget.service.update(
      widget.user.id,
      firstName: _firstName.text.trim(),
      lastName: _lastName.text.trim(),
      email: _email.text.trim(),
      phoneNumber: _optional(_phone),
      bio: _optional(_bio),
    );
    if (_changePassword) {
      await widget.service.changePassword(
        widget.user.id,
        newPassword: _newPassword.text,
        confirmPassword: _confirmPassword.text,
      );
    }
    if (mounted) {
      Navigator.of(context).pop(
        _changePassword
            ? 'Korisnik „${saved.fullName}” je izmijenjen i lozinka je '
                  'promijenjena.'
            : 'Korisnik „${saved.fullName}” je izmijenjen.',
      );
    }
  });

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return Scaffold(
      appBar: PageAppBar(
        title: 'Izmjena korisnika ${widget.user.username}',
        blockedReason: isSending ? 'Spremanje je u toku.' : null,
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: _formWidth),
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Form(
              key: formKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(
                    'Uloga: ${AdminLabels.role(widget.user.role)}',
                    style: theme.textTheme.bodyMedium,
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _firstName,
                    autofocus: true,
                    decoration: const InputDecoration(labelText: 'Ime'),
                    validator: Validators.personName,
                    forceErrorText: serverError('firstName'),
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _lastName,
                    decoration: const InputDecoration(labelText: 'Prezime'),
                    validator: Validators.personName,
                    forceErrorText: serverError('lastName'),
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _email,
                    keyboardType: TextInputType.emailAddress,
                    decoration: const InputDecoration(labelText: 'E-mail'),
                    validator: Validators.email,
                    forceErrorText: serverError('email'),
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _phone,
                    keyboardType: TextInputType.phone,
                    decoration: const InputDecoration(
                      labelText: 'Telefon (nije obavezan)',
                      hintText: '+38761123456',
                    ),
                    validator: Validators.phone,
                    forceErrorText: serverError('phoneNumber'),
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _bio,
                    minLines: 3,
                    maxLines: 6,
                    decoration: InputDecoration(
                      labelText: _isTrainer
                          ? 'Biografija'
                          : 'Biografija (nije obavezna)',
                      alignLabelWithHint: true,
                    ),
                    validator: _isTrainer
                        ? Validators.bio
                        : Validators.optionalBio,
                    forceErrorText: serverError('bio'),
                  ),
                  const SizedBox(height: 16),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('Izmijeni lozinku'),
                    subtitle: Text(
                      widget.isOwnAccount
                          ? 'Stara lozinka nije potrebna. Nakon promjene '
                                'bit ćete odjavljeni.'
                          : 'Stara lozinka nije potrebna. Korisnik će biti '
                                'odjavljen.',
                    ),
                    value: _changePassword,
                    onChanged: isSending
                        ? null
                        : (value) => setState(() {
                            _changePassword = value;
                            _newPassword.clear();
                            _confirmPassword.clear();
                          }),
                  ),
                  if (_changePassword) ...[
                    const SizedBox(height: 8),
                    TextFormField(
                      controller: _newPassword,
                      obscureText: true,
                      decoration: const InputDecoration(
                        labelText: 'Nova lozinka',
                        helperText: '8-100 znakova, najmanje jedno slovo i jedna cifra.',
                      ),
                      validator: Validators.newPassword,
                      forceErrorText: serverError('newPassword'),
                    ),
                    const SizedBox(height: 16),
                    TextFormField(
                      controller: _confirmPassword,
                      obscureText: true,
                      decoration: const InputDecoration(
                        labelText: 'Potvrda nove lozinke',
                      ),
                      validator: (value) =>
                          Validators.confirmPassword(value, _newPassword.text),
                      forceErrorText: serverError('confirmPassword'),
                    ),
                  ],
                  const SizedBox(height: 24),
                  SubmitButton(
                    label: 'Sačuvaj',
                    onPressed: _submit,
                    isSending: isSending,
                    sendingReason: 'Spremanje je u toku.',
                    error: formError,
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
