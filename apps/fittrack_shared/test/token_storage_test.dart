import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

/// Fails every call with [failure], the way a platform plugin does.
class FailingSecureStorage implements FlutterSecureStorage {
  FailingSecureStorage(this.failure);

  final Exception failure;

  @override
  dynamic noSuchMethod(Invocation invocation) => Future<Never>.error(failure);
}

void main() {
  // The types the Windows plugin throws; none of them is a PlatformException.
  for (final failure in <Exception>[
    const FormatException('corrupt'),
    const FileSystemException('locked'),
    Exception('WindowsException'),
  ]) {
    test('${failure.runtimeType} becomes TokenStorageException', () async {
      final storage = SecureTokenStorage(FailingSecureStorage(failure));
      final matcher = throwsA(
        isA<TokenStorageException>().having((e) => e.cause, 'cause', failure),
      );

      await expectLater(storage.read(), matcher);
      await expectLater(storage.write('t'), matcher);
      await expectLater(storage.clear(), matcher);
    });
  }
}
