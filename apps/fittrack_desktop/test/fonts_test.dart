import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

// Runs in the application, so it sees the fonts the application really bundles.
void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  test('the theme fonts are bundled from the shared package', () async {
    final manifest =
        jsonDecode(await rootBundle.loadString('FontManifest.json')) as List;
    final assetsByFamily = {
      for (final entry in manifest.cast<Map<String, dynamic>>())
        entry['family'] as String: [
          for (final font in entry['fonts'] as List)
            (font as Map<String, dynamic>)['asset'] as String,
        ],
    };
    final text = AppTheme.light().textTheme;

    for (final family in {
      text.titleLarge!.fontFamily!,
      text.bodyMedium!.fontFamily!,
    }) {
      expect(assetsByFamily, contains(family));
      for (final asset in assetsByFamily[family]!) {
        expect(asset, startsWith('packages/fittrack_shared/'));
        expect((await rootBundle.load(asset)).lengthInBytes, greaterThan(0));
      }
    }
  });
}
