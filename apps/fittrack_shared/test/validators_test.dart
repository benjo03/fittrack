import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('username is required and limited to 50 characters', () {
    expect(Validators.username(null), Validators.requiredMessage);
    expect(Validators.username('   '), Validators.requiredMessage);
    expect(Validators.username('a' * 50), isNull);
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
}
