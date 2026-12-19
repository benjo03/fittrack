import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('name needs 2 to 100 characters after trimming', () {
    expect(
      ExerciseValidators.name(null),
      ExerciseValidators.nameRequiredMessage,
    );
    expect(
      ExerciseValidators.name('   '),
      ExerciseValidators.nameRequiredMessage,
    );
    expect(ExerciseValidators.name(' A '), ExerciseValidators.nameMessage);
    expect(ExerciseValidators.name('Ab'), isNull);
    expect(ExerciseValidators.name('a' * 100), isNull);
    expect(ExerciseValidators.name('a' * 101), ExerciseValidators.nameMessage);
  });

  test('description is optional and limited to 2000 characters', () {
    expect(ExerciseValidators.description(null), isNull);
    expect(ExerciseValidators.description(''), isNull);
    expect(ExerciseValidators.description('a' * 2000), isNull);
    expect(
      ExerciseValidators.description('a' * 2001),
      ExerciseValidators.descriptionMessage,
    );
  });

  test('a dropdown without a choice names what to choose', () {
    expect(ExerciseValidators.muscleGroup(null), 'Odaberite mišićnu grupu.');
    expect(ExerciseValidators.muscleGroup(3), isNull);
    expect(ExerciseValidators.equipmentType(null), 'Odaberite vrstu opreme.');
    expect(ExerciseValidators.equipmentType(3), isNull);
  });

  test('the image type follows the extension, ignoring case', () {
    expect(ImageFormats.contentTypeOf('a.PNG'), 'image/png');
    expect(ImageFormats.contentTypeOf('a.b.jpeg'), 'image/jpeg');
    expect(ImageFormats.contentTypeOf('a.webp'), 'image/webp');
    expect(ImageFormats.contentTypeOf('a.svg'), isNull);
    expect(ImageFormats.contentTypeOf('png'), isNull);
  });
}
