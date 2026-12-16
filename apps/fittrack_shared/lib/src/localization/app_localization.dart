import 'package:material_ui/material_ui.dart';

/// Bosnian texts for the built-in widgets (menus, tooltips, pickers).
abstract final class AppLocalization {
  static const locale = Locale('bs');

  static const supportedLocales = [locale];

  /// Material, Cupertino and widget texts; built on `flutter_localizations`.
  static const delegates = GlobalMaterialLocalizations.delegates;
}
