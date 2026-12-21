/// Input rules for a news item, matching the API's `NewsMessages`.
abstract final class NewsValidators {
  static const titleMaxLength = 200;
  static const contentMaxLength = 10000;

  static const titleRequiredMessage = 'Naslov je obavezan.';
  static const titleMessage =
      'Naslov može imati najviše $titleMaxLength znakova.';
  static const contentRequiredMessage = 'Tekst je obavezan.';
  static const contentMessage =
      'Tekst može imati najviše $contentMaxLength znakova.';
  static const publishedAtMessage = 'Odaberite datum i vrijeme objave.';

  static String? title(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return titleRequiredMessage;
    }
    return text.length > titleMaxLength ? titleMessage : null;
  }

  static String? content(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return contentRequiredMessage;
    }
    return text.length > contentMaxLength ? contentMessage : null;
  }

  static String? publishedAt(DateTime? value) =>
      value == null ? publishedAtMessage : null;
}
