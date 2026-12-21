import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/form_page.dart';

/// Edits the personal data of the signed in user. A client also enters the
/// values the calorie recommender needs; a trainer keeps the ones stored.
class ProfileEditPage extends StatefulWidget {
  const ProfileEditPage({
    super.key,
    required this.session,
    required this.user,
    required this.profile,
  });

  final SessionController session;
  final User user;
  final ProfileService profile;

  @override
  State<ProfileEditPage> createState() => _ProfileEditPageState();
}

class _ProfileEditPageState extends State<ProfileEditPage> with ServerForm {
  static const _sendingReason = 'Profil se snima.';
  static const _recommenderHelp = 'Potrebno za preporuku kalorija.';

  late final _firstName = TextEditingController(text: widget.user.firstName);
  late final _lastName = TextEditingController(text: widget.user.lastName);
  late final _email = TextEditingController(text: widget.user.email);
  late final _phone = TextEditingController(text: widget.user.phoneNumber);
  late final _height = TextEditingController(
    text: widget.user.heightCm?.toString() ?? '',
  );
  late final _bio = TextEditingController(text: widget.user.bio);
  late final _dateOfBirthText = TextEditingController(
    text: _dateOfBirth == null ? '' : formatDate(_dateOfBirth!),
  );
  late DateTime? _dateOfBirth = widget.user.dateOfBirth;
  late String? _gender = widget.user.gender;

  bool _isDirty = false;

  bool get _isClient => widget.user.role == AppRoles.client;

  List<TextEditingController> get _controllers => [
    _firstName,
    _lastName,
    _email,
    _phone,
    _height,
    _bio,
  ];

  @override
  void dispose() {
    for (final controller in _controllers) {
      controller.dispose();
    }
    _dateOfBirthText.dispose();
    super.dispose();
  }

  void _onChanged() {
    final user = widget.user;
    final isDirty =
        _firstName.text != user.firstName ||
        _lastName.text != user.lastName ||
        _email.text != user.email ||
        _phone.text != (user.phoneNumber ?? '') ||
        _height.text != (user.heightCm?.toString() ?? '') ||
        _bio.text != (user.bio ?? '') ||
        _dateOfBirth != user.dateOfBirth ||
        _gender != user.gender;
    if (isDirty != _isDirty) {
      setState(() => _isDirty = isDirty);
    }
  }

  Future<void> _pickDateOfBirth() async {
    final today = DateTime.now();
    final picked = await showDatePicker(
      context: context,
      initialDate:
          _dateOfBirth ?? DateTime(today.year - 30, today.month, today.day),
      firstDate: DateTime(
        today.year - ProfileValidators.maxAgeYears,
        today.month,
        today.day,
      ),
      lastDate: DateTime(
        today.year - ProfileValidators.minAgeYears,
        today.month,
        today.day,
      ),
      helpText: 'Datum rođenja',
    );
    if (picked == null || !mounted) {
      return;
    }
    _dateOfBirthText.text = formatDate(picked);
    setState(() => _dateOfBirth = picked);
    _onChanged();
  }

  void _clearDateOfBirth() {
    _dateOfBirthText.clear();
    setState(() => _dateOfBirth = null);
    _onChanged();
  }

  Future<void> _submit() => submitForm(
    {
      'firstName',
      'lastName',
      'email',
      'phoneNumber',
      'bio',
      if (_isClient) ...['gender', 'dateOfBirth', 'heightCm'],
    },
    () async {
      final navigator = Navigator.of(context);
      final messenger = ScaffoldMessenger.of(context);
      final phone = _phone.text.trim();
      final bio = _bio.text.trim();
      final user = await widget.profile.update(
        firstName: _firstName.text.trim(),
        lastName: _lastName.text.trim(),
        email: _email.text.trim(),
        phoneNumber: phone.isEmpty ? null : phone,
        gender: _isClient ? _gender : widget.user.gender,
        dateOfBirth: _isClient ? _dateOfBirth : widget.user.dateOfBirth,
        heightCm: _isClient
            ? int.tryParse(_height.text.trim())
            : widget.user.heightCm,
        bio: bio.isEmpty ? null : bio,
      );
      widget.session.updateUser(user);
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(const SnackBar(content: Text('Profil je sačuvan.')));
      navigator.pop();
    },
  );

  Widget _field(
    TextEditingController controller, {
    required String label,
    required String name,
    required FormFieldValidator<String> validator,
    TextInputType? keyboardType,
    TextCapitalization capitalization = TextCapitalization.none,
    bool isFreeText = true,
    int maxLines = 1,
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
      keyboardType: keyboardType,
      textCapitalization: capitalization,
      textInputAction: maxLines == 1 ? TextInputAction.next : null,
      autocorrect: isFreeText,
      enableSuggestions: isFreeText,
      maxLines: maxLines,
    ),
  );

  List<Widget> _recommenderFields() {
    final today = DateTime.now();
    return [
      Padding(
        padding: const EdgeInsets.only(bottom: 16),
        child: DropdownButtonFormField<String?>(
          initialValue: _gender,
          decoration: const InputDecoration(
            labelText: 'Spol',
            helperText: _recommenderHelp,
            errorMaxLines: 3,
          ),
          forceErrorText: serverError('gender'),
          items: [
            const DropdownMenuItem<String?>(
              value: null,
              child: Text('Nije odabrano'),
            ),
            for (final gender in Genders.all)
              DropdownMenuItem<String?>(
                value: gender,
                child: Text(Genders.label(gender)),
              ),
          ],
          onChanged: (value) {
            setState(() => _gender = value);
            _onChanged();
          },
        ),
      ),
      Padding(
        padding: const EdgeInsets.only(bottom: 16),
        child: TextFormField(
          controller: _dateOfBirthText,
          readOnly: true,
          onTap: _pickDateOfBirth,
          decoration: InputDecoration(
            labelText: 'Datum rođenja',
            helperText: _recommenderHelp,
            errorMaxLines: 3,
            suffixIcon: _dateOfBirth == null
                ? const Icon(Icons.calendar_today)
                : IconButton(
                    icon: const Icon(Icons.clear),
                    tooltip: 'Ukloni datum rođenja',
                    onPressed: _clearDateOfBirth,
                  ),
          ),
          validator: (_) => ProfileValidators.birthDate(_dateOfBirth, today),
          forceErrorText: serverError('dateOfBirth'),
        ),
      ),
      _field(
        _height,
        label: 'Visina (cm)',
        name: 'heightCm',
        validator: ProfileValidators.height,
        keyboardType: TextInputType.number,
        isFreeText: false,
        helperText: _recommenderHelp,
      ),
    ];
  }

  @override
  Widget build(BuildContext context) {
    return FormPage(
      title: 'Uredi profil',
      formKey: formKey,
      blockedReason: isSending ? _sendingReason : null,
      isDirty: _isDirty,
      onChanged: _onChanged,
      children: [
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
        if (_isClient) ..._recommenderFields(),
        _field(
          _bio,
          label: _isClient ? 'Biografija (nije obavezno)' : 'Biografija',
          name: 'bio',
          validator: _isClient ? Validators.optionalBio : Validators.bio,
          keyboardType: TextInputType.multiline,
          capitalization: TextCapitalization.sentences,
          maxLines: 5,
        ),
        const SizedBox(height: 8),
        SubmitButton(
          label: 'Sačuvaj profil',
          onPressed: _submit,
          isSending: isSending,
          sendingReason: _sendingReason,
          error: formError,
        ),
      ],
    );
  }
}
