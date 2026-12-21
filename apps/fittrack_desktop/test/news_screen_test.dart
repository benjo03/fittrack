import 'dart:typed_data';

import 'package:fittrack_desktop/screens/date_time_picker.dart';
import 'package:fittrack_desktop/screens/news_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

NewsListItem listItem(
  int id,
  String title, {
  bool isScheduled = false,
  DateTime? publishedAt,
}) => NewsListItem(
  id: id,
  title: title,
  excerpt: 'Početak teksta $title',
  imageUrl: null,
  publishedAt: publishedAt ?? DateTime.utc(2026, 12, 20, 10, 5),
  isScheduled: isScheduled,
);

NewsDetails newsDetails(
  int id,
  String title, {
  bool isScheduled = false,
  DateTime? publishedAt,
}) => NewsDetails(
  id: id,
  title: title,
  content: 'Puni tekst $title',
  imageUrl: null,
  publishedAt: publishedAt ?? DateTime.utc(2026, 12, 20, 10, 5),
  isScheduled: isScheduled,
  authorName: 'Adnan Begić',
);

class FakeNewsService extends NewsService {
  FakeNewsService() : super(ApiClient(baseUrl: 'http://api.test'));

  final items = <NewsListItem>[
    listItem(3, 'Zakazana vijest', isScheduled: true),
    listItem(2, 'Druga vijest'),
    listItem(1, 'Prva vijest'),
  ];
  final searches = <String>[];
  final created = <(String, String, DateTime)>[];
  final updated = <int>[];
  final uploaded = <String>[];
  final deleted = <int>[];
  final detailCalls = <int>[];

  @override
  Future<PagedResult<NewsListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    searches.add(search);
    final found = items
        .where(
          (item) => item.title.toLowerCase().contains(search.toLowerCase()),
        )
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
  Future<NewsDetails> details(int id) async {
    detailCalls.add(id);
    final item = items.firstWhere((item) => item.id == id);
    return newsDetails(id, item.title, isScheduled: item.isScheduled);
  }

  @override
  Future<NewsDetails> create({
    required String title,
    required String content,
    required DateTime publishedAt,
  }) async {
    created.add((title, content, publishedAt));
    items.insert(0, listItem(9, title));
    return newsDetails(9, title, publishedAt: publishedAt.toUtc());
  }

  @override
  Future<NewsDetails> update(
    int id, {
    required String title,
    required String content,
    required DateTime publishedAt,
  }) async {
    updated.add(id);
    return newsDetails(id, title);
  }

  @override
  Future<NewsDetails> uploadImage(
    int id, {
    required String fileName,
    required List<int> bytes,
  }) async {
    uploaded.add(fileName);
    return newsDetails(id, 'Nova');
  }

  @override
  Future<void> delete(int id) async {
    deleted.add(id);
    items.removeWhere((item) => item.id == id);
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

Future<FakeNewsService> pumpScreen(
  WidgetTester tester, {
  DateTimePicker? pickDateTime,
}) async {
  final service = FakeNewsService();
  tester.view.physicalSize = const Size(1400, 1000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: NewsScreen(
        service: service,
        pickImage: () async => null,
        pickDateTime: pickDateTime ?? (context, initial) async => initial,
      ),
    ),
  );
  await tester.pumpAndSettle();
  return service;
}

void main() {
  testWidgets('lists the news with date and excerpt and marks scheduled ones', (
    tester,
  ) async {
    await pumpScreen(tester);

    expect(find.text('Prva vijest'), findsOneWidget);
    expect(find.textContaining('Početak teksta Druga vijest'), findsOneWidget);
    expect(find.text('Zakazano'), findsOneWidget);
    expect(find.byKey(const ValueKey('scheduled-3')), findsOneWidget);
    expect(find.byKey(const ValueKey('scheduled-2')), findsNothing);
    expect(find.textContaining('20.12.2026.'), findsWidgets);
  });

  testWidgets('search goes to the server by title', (tester) async {
    final service = await pumpScreen(tester);

    await tester.enterText(find.byType(TextField).first, 'druga');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();

    expect(service.searches.last, 'druga');
    expect(find.text('Druga vijest'), findsOneWidget);
    expect(find.text('Prva vijest'), findsNothing);

    await tester.enterText(find.byType(TextField).first, 'xyz');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    expect(find.text('Nijedna vijest ne odgovara pretrazi.'), findsOneWidget);
  });

  testWidgets('delete asks for confirmation and then deletes', (tester) async {
    final service = await pumpScreen(tester);
    final delete = find.widgetWithIcon(IconButton, Icons.delete_outline);

    await tester.tap(delete.at(1));
    await tester.pumpAndSettle();
    expect(find.text('Obrisati vijest?'), findsOneWidget);
    expect(service.deleted, isEmpty);

    await tester.tap(find.text('Otkaži'));
    await tester.pumpAndSettle();
    expect(service.deleted, isEmpty);

    await tester.tap(delete.at(1));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Obriši'));
    await tester.pumpAndSettle();

    expect(service.deleted, [2]);
    expect(find.text('Vijest je obrisana.'), findsOneWidget);
  });

  testWidgets('the form shows messages under the fields and sends nothing', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.text('Dodaj vijest'));
    await tester.pumpAndSettle();
    expect(find.byIcon(Icons.arrow_back), findsOneWidget);
    expect(find.byIcon(Icons.close), findsOneWidget);

    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();

    expect(find.text(NewsValidators.titleRequiredMessage), findsOneWidget);
    expect(find.text(NewsValidators.contentRequiredMessage), findsOneWidget);
    expect(find.text(NewsValidators.publishedAtMessage), findsOneWidget);
    expect(service.created, isEmpty);

    await tester.enterText(
      find.byType(TextFormField).first,
      'a' * (NewsValidators.titleMaxLength + 1),
    );
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();
    expect(find.text(NewsValidators.titleMessage), findsOneWidget);
  });

  testWidgets(
    'a new item is sent with the picked local time and shows on top',
    (tester) async {
      final picked = DateTime(2026, 12, 21, 15, 30);
      final service = await pumpScreen(
        tester,
        pickDateTime: (context, initial) async => picked,
      );

      await tester.tap(find.text('Dodaj vijest'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField).at(0), 'Nova vijest');
      await tester.enterText(find.byType(TextFormField).at(1), 'Tekst');
      await tester.tap(find.byKey(const ValueKey('published-at')));
      await tester.pumpAndSettle();
      expect(find.text('21.12.2026. 15:30'), findsOneWidget);

      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.created.single.$1, 'Nova vijest');
      expect(service.created.single.$3, picked);
      expect(find.text('Vijest je objavljena.'), findsOneWidget);
      expect(find.text('Vijesti'), findsOneWidget);
      final first = tester.getTopLeft(find.byKey(const ValueKey('news-9')));
      final second = tester.getTopLeft(find.byKey(const ValueKey('news-3')));
      expect(first.dy, lessThan(second.dy));
    },
  );

  testWidgets('editing reads the full text first and keeps the item', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(
      find.widgetWithIcon(IconButton, Icons.edit_outlined).at(2),
    );
    await tester.pumpAndSettle();

    expect(service.detailCalls, [1]);
    expect(find.text('Izmjena vijesti'), findsOneWidget);
    expect(find.text('Puni tekst Prva vijest'), findsOneWidget);

    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();

    expect(service.updated, [1]);
    expect(find.text('Vijest je izmijenjena.'), findsOneWidget);
  });

  test('a date and a time become one local time', () {
    final combined = combineLocalDateAndTime(
      DateTime(2026, 7, 1, 13, 45),
      const TimeOfDay(hour: 0, minute: 30),
    );

    expect(combined, DateTime(2026, 7, 1, 0, 30));
    expect(combined.isUtc, isFalse);
  });
}
