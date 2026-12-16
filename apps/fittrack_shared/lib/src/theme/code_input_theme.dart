import 'package:material_ui/material_ui.dart';

/// How the boxes of a `CodeInput` look. Built from the color scheme and the
/// text theme, so it follows light and dark mode.
class CodeInputTheme extends ThemeExtension<CodeInputTheme> {
  const CodeInputTheme({
    required this.enabledBorder,
    required this.activeBorder,
    required this.errorBorder,
    required this.borderRadius,
    required this.digitStyle,
  });

  factory CodeInputTheme.from(ColorScheme colors, TextTheme text) =>
      CodeInputTheme(
        enabledBorder: BorderSide(color: colors.outline),
        activeBorder: BorderSide(color: colors.primary, width: 2),
        errorBorder: BorderSide(color: colors.error, width: 2),
        borderRadius: const BorderRadius.all(Radius.circular(8)),
        digitStyle: text.headlineSmall?.copyWith(color: colors.onSurface),
      );

  final BorderSide enabledBorder;
  final BorderSide activeBorder;
  final BorderSide errorBorder;
  final BorderRadius borderRadius;
  final TextStyle? digitStyle;

  @override
  CodeInputTheme copyWith({
    BorderSide? enabledBorder,
    BorderSide? activeBorder,
    BorderSide? errorBorder,
    BorderRadius? borderRadius,
    TextStyle? digitStyle,
  }) => CodeInputTheme(
    enabledBorder: enabledBorder ?? this.enabledBorder,
    activeBorder: activeBorder ?? this.activeBorder,
    errorBorder: errorBorder ?? this.errorBorder,
    borderRadius: borderRadius ?? this.borderRadius,
    digitStyle: digitStyle ?? this.digitStyle,
  );

  @override
  CodeInputTheme lerp(CodeInputTheme? other, double t) {
    if (other == null) {
      return this;
    }
    return CodeInputTheme(
      enabledBorder: BorderSide.lerp(enabledBorder, other.enabledBorder, t),
      activeBorder: BorderSide.lerp(activeBorder, other.activeBorder, t),
      errorBorder: BorderSide.lerp(errorBorder, other.errorBorder, t),
      borderRadius: BorderRadius.lerp(borderRadius, other.borderRadius, t)!,
      digitStyle: TextStyle.lerp(digitStyle, other.digitStyle, t),
    );
  }
}
