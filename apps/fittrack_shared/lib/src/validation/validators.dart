/// Input rules that match the API's `ValidationRules` and `ValidationMessages`.
/// Every value except a password is checked the way it is sent: trimmed.
abstract final class Validators {
  static const usernameMinLength = 3;
  static const usernameMaxLength = 50;
  static const passwordMaxLength = 100;
  static const emailMaxLength = 256;
  static const personNameMaxLength = 100;
  static const phoneMaxLength = 30;
  static const bioMaxLength = 1000;

  static const requiredMessage = 'Polje je obavezno.';
  static const usernameMessage =
      'Korisničko ime mora imati $usernameMinLength-$usernameMaxLength '
      'znakova: slova, brojevi, tačka, crtica ili donja crta.';
  static const usernameTooLongMessage =
      'Korisničko ime može imati najviše $usernameMaxLength znakova.';
  static const passwordMessage =
      'Lozinka mora imati 8-$passwordMaxLength znakova, najmanje jedno slovo '
      'i jednu cifru.';
  static const passwordTooLongMessage =
      'Lozinka može imati najviše $passwordMaxLength znakova.';
  static const passwordsDoNotMatchMessage = 'Lozinke se ne podudaraju.';
  static const emailMessage = 'Unesite e-mail u formatu ime@domena.com.';
  static const phoneMessage =
      'Telefon mora imati 6-15 cifara, npr. +38761123456.';
  static const personNameMessage = 'Najviše $personNameMaxLength znakova.';
  static const bioMessage = 'Najviše $bioMaxLength znakova.';
  static const resetCodeMessage = 'Kod mora imati 6 cifara.';
  static const rejectionReasonMaxLength = 1000;
  static const rejectionReasonRequiredMessage = 'Razlog odbijanja je obavezan.';
  static const rejectionReasonTooLongMessage =
      'Razlog može imati najviše $rejectionReasonMaxLength znakova.';
  static const reasonMaxLength = 1000;
  static const reasonRequiredMessage = 'Razlog je obavezan.';
  static const reasonTooLongMessage =
      'Razlog može imati najviše $reasonMaxLength znakova.';
  static const chatMessageMaxLength = 2000;
  static const chatMessageRequiredMessage = 'Poruka ne smije biti prazna.';
  static const chatMessageTooLongMessage =
      'Poruka može imati najviše $chatMessageMaxLength znakova.';
  static const ratingMin = 1;
  static const ratingMax = 5;
  static const ratingRequiredMessage = 'Ocjena je obavezna.';
  static const ratingRangeMessage =
      'Ocjena mora biti od $ratingMin do $ratingMax.';
  static const commentMaxLength = 1000;
  static const commentTooLongMessage =
      'Komentar može imati najviše $commentMaxLength znakova.';
  static const referenceNameMaxLength = 100;
  static const referenceNameRequiredMessage = 'Naziv je obavezan.';
  static const referenceNameTooLongMessage =
      'Naziv može imati najviše $referenceNameMaxLength znakova.';

  static final _username = RegExp(r'^[\p{L}\p{Nd}._-]+$', unicode: true);
  static final _email = RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$');
  static final _phone = RegExp(r'^\+?(?:[0-9] ?){5,14}[0-9]$');
  static final _password = RegExp(
    r'^(?=.*\p{L})(?=.*\p{Nd}).{8,100}$',
    unicode: true,
  );
  static final _resetCode = RegExp(r'^[0-9]{6}$');

  static String? username(String? value) =>
      _requiredWithin(value?.trim(), usernameMaxLength, usernameTooLongMessage);

  /// For signing in: strength rules apply only when a password is set.
  static String? loginPassword(String? value) =>
      _requiredWithin(value, passwordMaxLength, passwordTooLongMessage);

  static String? newUsername(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return requiredMessage;
    }
    final isValid =
        text.length >= usernameMinLength &&
        text.length <= usernameMaxLength &&
        _username.hasMatch(text);
    return isValid ? null : usernameMessage;
  }

  static String? newPassword(String? value) {
    if (value == null || value.trim().isEmpty) {
      return requiredMessage;
    }
    return _password.hasMatch(value) ? null : passwordMessage;
  }

  static String? confirmPassword(String? value, String password) {
    if (value == null || value.trim().isEmpty) {
      return requiredMessage;
    }
    return value == password ? null : passwordsDoNotMatchMessage;
  }

  static String? email(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return requiredMessage;
    }
    return text.length <= emailMaxLength && _email.hasMatch(text)
        ? null
        : emailMessage;
  }

  static String? personName(String? value) =>
      _requiredWithin(value?.trim(), personNameMaxLength, personNameMessage);

  /// The phone number may be left out.
  static String? phone(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return null;
    }
    return text.length <= phoneMaxLength && _phone.hasMatch(text)
        ? null
        : phoneMessage;
  }

  static String? bio(String? value) =>
      _requiredWithin(value?.trim(), bioMaxLength, bioMessage);

  /// The bio of a client may be left out; a trainer needs one ([bio]).
  static String? optionalBio(String? value) {
    final text = value?.trim() ?? '';
    return text.length > bioMaxLength ? bioMessage : null;
  }

  static String? rejectionReason(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return rejectionReasonRequiredMessage;
    }
    return text.length > rejectionReasonMaxLength
        ? rejectionReasonTooLongMessage
        : null;
  }

  /// A chat message, checked the way it is sent: trimmed.
  static String? chatMessage(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return chatMessageRequiredMessage;
    }
    return text.length > chatMessageMaxLength
        ? chatMessageTooLongMessage
        : null;
  }

  /// The reason of a reject or a cancel of a purchase.
  static String? reason(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return reasonRequiredMessage;
    }
    return text.length > reasonMaxLength ? reasonTooLongMessage : null;
  }

  /// The stars of a trainer rating.
  static String? rating(int? value) {
    if (value == null) {
      return ratingRequiredMessage;
    }
    return value < ratingMin || value > ratingMax ? ratingRangeMessage : null;
  }

  /// The comment of a rating may be left out.
  static String? reviewComment(String? value) {
    final text = value?.trim() ?? '';
    return text.length > commentMaxLength ? commentTooLongMessage : null;
  }

  /// The name of a muscle group, equipment type or split type.
  static String? referenceName(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return referenceNameRequiredMessage;
    }
    return text.length > referenceNameMaxLength
        ? referenceNameTooLongMessage
        : null;
  }

  static String? resetCode(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return requiredMessage;
    }
    return _resetCode.hasMatch(text) ? null : resetCodeMessage;
  }

  static String? _requiredWithin(String? value, int maxLength, String tooLong) {
    if (value == null || value.trim().isEmpty) {
      return requiredMessage;
    }
    return value.length > maxLength ? tooLong : null;
  }
}
