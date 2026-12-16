import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  late TextEditingController controller;
  late GlobalKey<FormState> formKey;

  Future<void> pumpInput(WidgetTester tester, {String? serverError}) async {
    controller = TextEditingController();
    addTearDown(controller.dispose);
    formKey = GlobalKey<FormState>();
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        locale: AppLocalization.locale,
        supportedLocales: AppLocalization.supportedLocales,
        localizationsDelegates: AppLocalization.delegates,
        home: Scaffold(
          body: Form(
            key: formKey,
            child: CodeInput(
              controller: controller,
              label: 'Kod',
              validator: Validators.resetCode,
              forceErrorText: serverError,
            ),
          ),
        ),
      ),
    );
  }

  String box(WidgetTester tester, int index) => tester
      .widget<Text>(
        find.descendant(
          of: find.byKey(ValueKey('code-box-$index')),
          matching: find.byType(Text),
        ),
      )
      .data!;

  List<String> boxes(WidgetTester tester) => [
    for (var i = 0; i < 6; i++) box(tester, i),
  ];

  BorderSide border(WidgetTester tester, int index) {
    final container = tester.widget<Container>(
      find.byKey(ValueKey('code-box-$index')),
    );
    return ((container.decoration! as BoxDecoration).border! as Border).top;
  }

  CodeInputTheme style(WidgetTester tester) =>
      Theme.of(tester.element(find.byType(CodeInput)))
          .extension<CodeInputTheme>()!;

  void putOnClipboard(WidgetTester tester, String text) {
    tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
      SystemChannels.platform,
      (call) async => switch (call.method) {
        'Clipboard.getData' => {'text': text},
        'Clipboard.hasStrings' => {'value': true},
        _ => null,
      },
    );
  }

  testWidgets('typing fills one box after another', (tester) async {
    await pumpInput(tester);

    await tester.enterText(find.byType(TextField), '1');
    await tester.pump();
    expect(boxes(tester), ['1', '', '', '', '', '']);
    expect(border(tester, 1), style(tester).activeBorder);
    expect(border(tester, 0), style(tester).enabledBorder);

    await tester.enterText(find.byType(TextField), '12');
    await tester.pump();
    expect(boxes(tester), ['1', '2', '', '', '', '']);
    expect(border(tester, 2), style(tester).activeBorder);
  });

  testWidgets('only six digits are kept', (tester) async {
    await pumpInput(tester);

    await tester.enterText(find.byType(TextField), 'ab12-34');
    expect(controller.text, '1234');

    await tester.enterText(find.byType(TextField), '123456');
    await tester.enterText(find.byType(TextField), '1234567');
    expect(controller.text, '123456');
  });

  testWidgets('backspace empties the last box and moves back', (tester) async {
    await pumpInput(tester);
    await tester.enterText(find.byType(TextField), '123');
    await tester.pump();

    await tester.sendKeyEvent(LogicalKeyboardKey.backspace);
    await tester.pump();

    expect(controller.text, '12');
    expect(boxes(tester), ['1', '2', '', '', '', '']);
    expect(border(tester, 2), style(tester).activeBorder);
  });

  testWidgets('a code pasted from the menu fills all boxes', (tester) async {
    putOnClipboard(tester, '654 321');
    await pumpInput(tester);

    await tester.longPress(find.byType(TextField));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Zalijepi'));
    await tester.pumpAndSettle();

    expect(controller.text, '654321');
    expect(boxes(tester), ['6', '5', '4', '3', '2', '1']);
  });

  testWidgets('a pasted code replaces typed digits', (tester) async {
    putOnClipboard(tester, '654321');
    await pumpInput(tester);
    await tester.enterText(find.byType(TextField), '12');

    await tester
        .state<EditableTextState>(find.byType(EditableText))
        .pasteText(SelectionChangedCause.keyboard);
    await tester.pump();

    expect(controller.text, '654321');
  });

  testWidgets('the validation error is shown under the boxes', (tester) async {
    await pumpInput(tester);
    await tester.enterText(find.byType(TextField), '12');

    expect(formKey.currentState!.validate(), isFalse);
    await tester.pump();

    final message = find.text(Validators.resetCodeMessage);
    expect(message, findsOneWidget);
    expect(
      tester.getTopLeft(message).dy,
      greaterThan(
        tester.getBottomLeft(find.byKey(const ValueKey('code-box-0'))).dy,
      ),
    );
    final context = tester.element(find.byType(CodeInput));
    expect(
      tester.widget<Text>(message).style!.color,
      Theme.of(context).colorScheme.error,
    );
    expect(border(tester, 0), style(tester).errorBorder);
  });

  testWidgets('a server error is shown the same way', (tester) async {
    await pumpInput(tester, serverError: 'Poruka servera.');

    expect(find.text('Poruka servera.'), findsOneWidget);
    expect(border(tester, 5), style(tester).errorBorder);
  });

  testWidgets('screen readers get one labelled number field', (tester) async {
    final semantics = tester.ensureSemantics();
    await pumpInput(tester);

    expect(find.bySemanticsLabel(RegExp('Kod')), findsOneWidget);
    final input = tester.widget<TextField>(find.byType(TextField));
    expect(input.keyboardType, TextInputType.number);
    expect(input.autofillHints, [AutofillHints.oneTimeCode]);
    semantics.dispose();
  });
}
