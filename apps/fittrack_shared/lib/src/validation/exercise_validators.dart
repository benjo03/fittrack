/// Input rules for an exercise, matching the API's `ExerciseMessages`.
abstract final class ExerciseValidators {
  static const nameMinLength = 2;
  static const nameMaxLength = 100;
  static const descriptionMaxLength = 2000;

  static const nameMessage =
      'Naziv mora imati $nameMinLength do $nameMaxLength znakova.';
  static const nameRequiredMessage = 'Naziv je obavezan.';
  static const descriptionMessage =
      'Opis može imati najviše $descriptionMaxLength znakova.';
  static const muscleGroupMessage = 'Odaberite mišićnu grupu.';
  static const equipmentTypeMessage = 'Odaberite vrstu opreme.';

  static String? name(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return nameRequiredMessage;
    }
    return text.length < nameMinLength || text.length > nameMaxLength
        ? nameMessage
        : null;
  }

  /// The description may be left out.
  static String? description(String? value) =>
      (value?.trim().length ?? 0) > descriptionMaxLength
      ? descriptionMessage
      : null;

  static String? muscleGroup(int? value) =>
      value == null ? muscleGroupMessage : null;

  static String? equipmentType(int? value) =>
      value == null ? equipmentTypeMessage : null;
}
