import 'package:fittrack_desktop/screens/reference_data_labels.dart';
import 'package:fittrack_desktop/screens/reference_data_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

class FakeReferenceService extends ReferenceDataService {
  FakeReferenceService()
    : super(ApiClient(baseUrl: 'http://api.test'), '/muscle-groups');

  final items = <ReferenceItem>[
    const ReferenceItem(id: 2, name: 'Leđa', usageCount: 3),
    const ReferenceItem(id: 1, name: 'Noge', usageCount: 0),
  ];
  final searches = <String>[];
  final created = <String>[];
  final deleted = <int>[];
  ApiException? createFailure;
  ApiException? deleteFailure;

  @override
  Future<PagedResult<ReferenceItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    searches.add(search);
    final found = items
        .where((item) => item.name.toLowerCase().contains(search.toLowerCase()))
        .toList();
    return PagedResult(
      items: found,
      page: 1,
      pageSize: pageSize,
      totalCount: found.length,
      totalPages: 1,
    );
  }

  @override
  Future<ReferenceItem> create(String name) async {
    final failure = createFailure;
    if (failure != null) {
      throw failure;
    }
    created.add(name);
    final item = ReferenceItem(id: 9, name: name, usageCount: 0);
    items.insert(0, item);
    return item;
  }

  @override
  Future<void> delete(int id) async {
    final failure = deleteFailure;
    if (failure != null) {
      throw failure;
    }
    deleted.add(id);
    items.removeWhere((item) => item.id == id);
  }
}

Future<FakeReferenceService> pumpScreen(WidgetTester tester) async {
  final service = FakeReferenceService();
  tester.view.physicalSize = const Size(1400, 900);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: ReferenceDataScreen(
        service: service,
        labels: ReferenceDataLabels.muscleGroups,
      ),
    ),
  );
  await tester.pumpAndSettle();
  return service;
}

void main() {
  testWidgets('lists the items with their usage and no ids', (tester) async {
    await pumpScreen(tester);

    expect(find.text('Leđa'), findsOneWidget);
    expect(find.text('Broj vježbi: 3'), findsOneWidget);
    expect(find.text('Broj vježbi: 0'), findsOneWidget);
    expect(find.textContaining('9'), findsNothing);
  });

  testWidgets('delete is disabled with the reason for an item in use', (
    tester,
  ) async {
    await pumpScreen(tester);

    final buttons = tester.widgetList<IconButton>(
      find.widgetWithIcon(IconButton, Icons.delete_outline),
    );

    expect(buttons.first.onPressed, isNull);
    expect(
      buttons.first.tooltip,
      'Brisanje nije moguće: mišićna grupa se koristi u vježbama '
      '(broj vježbi: 3).',
    );
    expect(buttons.last.onPressed, isNotNull);
  });

  testWidgets('search is sent to the server', (tester) async {
    final service = await pumpScreen(tester);

    await tester.enterText(find.byType(TextField), 'nog');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();

    expect(service.searches.last, 'nog');
    expect(find.text('Leđa'), findsNothing);
    expect(find.text('Noge'), findsOneWidget);
  });

  testWidgets('an empty or too long name shows the message under the field', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.text('Dodaj mišićnu grupu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();
    expect(find.text(Validators.referenceNameRequiredMessage), findsOneWidget);

    await tester.enterText(find.byType(TextFormField), 'a' * 101);
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();
    expect(find.text(Validators.referenceNameTooLongMessage), findsOneWidget);
    expect(service.created, isEmpty);
  });

  testWidgets('a saved item shows on top with a concrete message', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.text('Dodaj mišićnu grupu'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField), '  Ruke ');
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();

    expect(service.created, ['Ruke']);
    expect(find.text('Mišićna grupa „Ruke” je dodana.'), findsOneWidget);
    expect(find.byType(AlertDialog), findsNothing);
    expect(
      tester.getTopLeft(find.text('Ruke')).dy,
      lessThan(tester.getTopLeft(find.text('Leđa')).dy),
    );
  });

  testWidgets('the dialog closes with X without saving', (tester) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.text('Dodaj mišićnu grupu'));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Zatvori'));
    await tester.pumpAndSettle();

    expect(find.byType(AlertDialog), findsNothing);
    expect(service.created, isEmpty);
  });

  testWidgets(
    'the server message for a duplicate name is shown under the field',
    (tester) async {
      final service = await pumpScreen(tester);
      service.createFailure = const ApiException(
        'Mišićna grupa s tim nazivom već postoji.',
        statusCode: 409,
        fieldErrors: {
          'name': ['Mišićna grupa s tim nazivom već postoji.'],
        },
      );

      await tester.tap(find.text('Dodaj mišićnu grupu'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField), 'noge');
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(
        find.text('Mišićna grupa s tim nazivom već postoji.'),
        findsOneWidget,
      );
      expect(find.byType(AlertDialog), findsOneWidget);
    },
  );

  testWidgets('delete asks first and cancelling deletes nothing', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.byTooltip('Obriši'));
    await tester.pumpAndSettle();
    expect(find.text('Brisanje mišićne grupe'), findsOneWidget);

    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();

    expect(service.deleted, isEmpty);
    expect(find.text('Noge'), findsOneWidget);
  });

  testWidgets('confirmed delete removes the item and says so', (tester) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.byTooltip('Obriši'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Obriši'));
    await tester.pumpAndSettle();

    expect(service.deleted, [1]);
    expect(find.text('Mišićna grupa „Noge” je obrisana.'), findsOneWidget);
    expect(find.text('Noge'), findsNothing);
  });

  testWidgets('a delete refused by the server shows its message', (
    tester,
  ) async {
    final service = await pumpScreen(tester);
    service.deleteFailure = const ApiException(
      'Mišićna grupa se ne može obrisati.',
      statusCode: 409,
    );

    await tester.tap(find.byTooltip('Obriši'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Obriši'));
    await tester.pumpAndSettle();

    expect(find.text('Mišićna grupa se ne može obrisati.'), findsOneWidget);
  });

  testWidgets('the usage count opens the page of the records that use it', (
    tester,
  ) async {
    final service = FakeReferenceService();
    tester.view.physicalSize = const Size(1400, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    ReferenceItem? opened;
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        locale: AppLocalization.locale,
        supportedLocales: AppLocalization.supportedLocales,
        localizationsDelegates: AppLocalization.delegates,
        home: ReferenceDataScreen(
          service: service,
          labels: ReferenceDataLabels.muscleGroups,
          usageScreenBuilder: (item) {
            opened = item;
            return const Scaffold(body: Text('Vježbe te grupe'));
          },
        ),
      ),
    );
    await tester.pumpAndSettle();

    // An item that nothing uses has no link.
    await tester.tap(find.text('Broj vježbi: 0'));
    await tester.pumpAndSettle();
    expect(opened, isNull);

    await tester.tap(find.text('Broj vježbi: 3'));
    await tester.pumpAndSettle();

    expect(opened?.name, 'Leđa');
    expect(find.text('Vježbe te grupe'), findsOneWidget);
  });
}
