import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('Back and X appear only on a pushed page', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(appBar: PageAppBar(title: 'first')),
      ),
    );
    expect(find.byTooltip('Nazad'), findsNothing);
    expect(find.byTooltip('Zatvori'), findsNothing);

    final navigator = tester.state<NavigatorState>(find.byType(Navigator));
    navigator.push(
      MaterialPageRoute<void>(
        builder: (_) => const Scaffold(appBar: PageAppBar(title: 'second')),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.byTooltip('Nazad'), findsOneWidget);

    await tester.tap(find.byTooltip('Zatvori'));
    await tester.pumpAndSettle();
    expect(find.text('first'), findsOneWidget);
    expect(find.text('second'), findsNothing);
  });

  testWidgets('built-in widget texts are Bosnian', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        locale: AppLocalization.locale,
        supportedLocales: AppLocalization.supportedLocales,
        localizationsDelegates: AppLocalization.delegates,
        home: Scaffold(),
      ),
    );

    final texts = MaterialLocalizations.of(
      tester.element(find.byType(Scaffold)),
    );
    expect(texts.copyButtonLabel, 'Kopiraj');
    expect(texts.pasteButtonLabel, 'Zalijepi');
    expect(texts.cutButtonLabel, 'Izreži');
    expect(texts.backButtonTooltip, 'Nazad');
  });

  test('headings use Poppins and body text uses Inter from this package', () {
    for (final theme in [AppTheme.light(), AppTheme.dark()]) {
      final text = theme.textTheme;
      for (final style in [
        text.displaySmall,
        text.headlineMedium,
        text.titleLarge,
      ]) {
        expect(style?.fontFamily, 'packages/fittrack_shared/Poppins');
      }
      for (final style in [text.bodyLarge, text.bodyMedium, text.labelLarge]) {
        expect(style?.fontFamily, 'packages/fittrack_shared/Inter');
      }
    }
    expect(AppTheme.light().colorScheme.primary, const Color(0xff415f91));
    expect(AppTheme.dark().colorScheme.primary, const Color(0xffaac7ff));
  });
}
