/// Input rules that match the API's `ValidationRules` and `ValidationMessages`.
abstract final class Validators {
  static const usernameMaxLength = 50;
  static const passwordMaxLength = 100;

  static const requiredMessage = 'Polje je obavezno.';
  static const usernameTooLongMessage =
      'Korisničko ime može imati najviše $usernameMaxLength znakova.';
  static const passwordTooLongMessage =
      'Lozinka može imati najviše $passwordMaxLength znakova.';

  static String? username(String? value) =>
      _requiredWithin(value, usernameMaxLength, usernameTooLongMessage);

  /// For signing in: strength rules apply only when a password is set.
  static String? loginPassword(String? value) =>
      _requiredWithin(value, passwordMaxLength, passwordTooLongMessage);

  static String? _requiredWithin(String? value, int maxLength, String tooLong) {
    if (value == null || value.trim().isEmpty) {
      return requiredMessage;
    }
    return value.length > maxLength ? tooLong : null;
  }
}
