/// Input rules of the profile that only the profile has, matching the API's
/// `ValidationRules` and `ValidationMessages`.
abstract final class ProfileValidators {
  static const minHeightCm = 50;
  static const maxHeightCm = 260;
  static const minAgeYears = 13;
  static const maxAgeYears = 120;

  static const heightMessage =
      'Visina mora biti između $minHeightCm i $maxHeightCm cm.';
  static const heightFormatMessage =
      'Unesite visinu u cm, cijeli broj od $minHeightCm do $maxHeightCm.';
  static const birthDateMessage =
      'Korisnik mora imati između $minAgeYears i $maxAgeYears godina.';

  /// Optional: empty is valid. [text] is the whole-number height in cm.
  static String? height(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return null;
    }
    final height = int.tryParse(text);
    if (height == null) {
      return heightFormatMessage;
    }
    return height < minHeightCm || height > maxHeightCm ? heightMessage : null;
  }

  /// Optional: null is valid. [today] is the calendar date of the device.
  static String? birthDate(DateTime? value, DateTime today) {
    if (value == null) {
      return null;
    }
    final day = DateTime(value.year, value.month, value.day);
    final youngest = DateTime(today.year - minAgeYears, today.month, today.day);
    final oldest = DateTime(today.year - maxAgeYears, today.month, today.day);
    return !day.isAfter(youngest) && !day.isBefore(oldest)
        ? null
        : birthDateMessage;
  }
}
