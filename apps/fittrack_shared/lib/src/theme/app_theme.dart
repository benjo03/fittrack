import 'package:material_ui/material_ui.dart';

import 'code_input_theme.dart';
import 'color_schemes.dart';

/// The one theme of both applications: see docs/DESIGN.md.
abstract final class AppTheme {
  static const _package = 'fittrack_shared';
  static const _headingFont = 'Poppins';
  static const _bodyFont = 'Inter';

  static ThemeData light() => _build(lightColorScheme);

  static ThemeData dark() => _build(darkColorScheme);

  static ThemeData _build(ColorScheme colorScheme) {
    final base = ThemeData(
      colorScheme: colorScheme,
      fontFamily: _bodyFont,
      package: _package,
    );
    final text = base.textTheme;
    TextStyle? heading(TextStyle? style) =>
        style?.copyWith(fontFamily: _headingFont, package: _package);

    final textTheme = text.copyWith(
      displayLarge: heading(text.displayLarge),
      displayMedium: heading(text.displayMedium),
      displaySmall: heading(text.displaySmall),
      headlineLarge: heading(text.headlineLarge),
      headlineMedium: heading(text.headlineMedium),
      headlineSmall: heading(text.headlineSmall),
      titleLarge: heading(text.titleLarge),
      titleMedium: heading(text.titleMedium),
      titleSmall: heading(text.titleSmall),
    );

    return base.copyWith(
      textTheme: textTheme,
      extensions: [CodeInputTheme.from(colorScheme, textTheme)],
    );
  }
}
