import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('username is required and limited to 50 characters', () {
    expect(Validators.username(null), Validators.requiredMessage);
    expect(Validators.username('   '), Validators.requiredMessage);
    expect(Validators.username('a' * 50), isNull);
    expect(Validators.username(' ${'a' * 50} '), isNull);
    expect(Validators.username('a' * 51), Validators.usernameTooLongMessage);
  });

  test('login password is required and limited to 100 characters', () {
    expect(Validators.loginPassword(''), Validators.requiredMessage);
    expect(Validators.loginPassword('a' * 100), isNull);
    expect(
      Validators.loginPassword('a' * 101),
      Validators.passwordTooLongMessage,
    );
  });

  test('a new username has 3 to 50 letters, digits, dots, dashes', () {
    expect(Validators.newUsername(' '), Validators.requiredMessage);
    expect(Validators.newUsername('ab'), Validators.usernameMessage);
    expect(Validators.newUsername('a b c'), Validators.usernameMessage);
    expect(Validators.newUsername('a' * 51), Validators.usernameMessage);
    expect(Validators.newUsername(' čedo_1.a-b '), isNull);
  });

  test('a new password needs 8 characters, a letter and a digit', () {
    expect(Validators.newPassword(''), Validators.requiredMessage);
    for (final value in ['abc1234', 'abcdefgh', '12345678', 'a1' * 51]) {
      expect(Validators.newPassword(value), Validators.passwordMessage);
    }
    expect(Validators.newPassword('lozinka1'), isNull);
  });

  test('the confirmation must equal the password', () {
    expect(Validators.confirmPassword('', 'a'), Validators.requiredMessage);
    expect(
      Validators.confirmPassword('b', 'a'),
      Validators.passwordsDoNotMatchMessage,
    );
    expect(Validators.confirmPassword('a', 'a'), isNull);
  });

  test('e-mail and phone formats are checked, the phone may be left out', () {
    expect(Validators.email(''), Validators.requiredMessage);
    expect(Validators.email('ime@domena'), Validators.emailMessage);
    expect(Validators.email('${'a' * 251}@b.com'), Validators.emailMessage);
    expect(Validators.email(' ime@domena.com '), isNull);
    expect(Validators.phone(''), isNull);
    expect(Validators.phone('12345'), Validators.phoneMessage);
    expect(Validators.phone('061-123-456'), Validators.phoneMessage);
    expect(Validators.phone('+38761123456'), isNull);
  });

  test('names and biography are required and limited', () {
    expect(Validators.personName(' '), Validators.requiredMessage);
    expect(Validators.personName('a' * 101), Validators.personNameMessage);
    expect(Validators.bio(''), Validators.requiredMessage);
    expect(Validators.bio('a' * 1001), Validators.bioMessage);
    expect(Validators.bio('a' * 1000), isNull);
  });

  test('the reset code has six digits', () {
    expect(Validators.resetCode(''), Validators.requiredMessage);
    expect(Validators.resetCode('12345'), Validators.resetCodeMessage);
    expect(Validators.resetCode('12345a'), Validators.resetCodeMessage);
    expect(Validators.resetCode('000000'), isNull);
  });
}
