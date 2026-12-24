import 'dart:typed_data';

import 'package:fittrack_mobile/workout/active_workout_controller.dart';
import 'package:fittrack_mobile/screens/client_home_screen.dart';
import 'package:fittrack_mobile/widgets/latest_news_section.dart';
import 'package:fittrack_mobile/screens/news_list_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'progress_fakes.dart';
import 'workout_fakes.dart';

NewsListItem listItem(int id, String title) => NewsListItem(
  id: id,
  title: title,
  excerpt: 'Početak teksta $title',
  imageUrl: '/news/$id/image?v=abc',
  publishedAt: DateTime.utc(2026, 12, 20, 10, 5),
  isScheduled: false,
);

class FakeNewsService extends NewsService {
  FakeNewsService(this.items) : super(ApiClient(baseUrl: 'http://api.test'));

  List<NewsListItem> items;
  ApiException? failure;
  ApiException? detailsFailure;
  final pageSizes = <int>[];
  final pages = <int>[];
  final detailCalls = <int>[];

  @override
  Future<PagedResult<NewsListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    final error = failure;
    if (error != null) {
      throw error;
    }
    pages.add(page);
    pageSizes.add(pageSize);
    final start = (page - 1) * pageSize;
    final slice = items.skip(start).take(pageSize).toList();
    return PagedResult(
      items: slice,
      page: page,
      pageSize: pageSize,
      totalCount: items.length,
      totalPages: (items.length / pageSize).ceil(),
    );
  }

  @override
  Future<NewsDetails> details(int id) async {
    detailCalls.add(id);
    final error = detailsFailure;
    if (error != null) {
      throw error;
    }
    final item = items.firstWhere((item) => item.id == id);
    return NewsDetails(
      id: id,
      title: item.title,
      content: 'Puni tekst ${item.title}',
      imageUrl: item.imageUrl,
      publishedAt: item.publishedAt,
      isScheduled: false,
      authorName: 'Adnan Begić',
    );
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

User client() => const User(
  username: 'client',
  email: 'client@example.com',
  firstName: 'Emir',
  lastName: 'Softić',
  role: AppRoles.client,
);

Future<void> pumpHome(WidgetTester tester, NewsService service) async {
  tester.view.physicalSize = const Size(800, 2600);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.dark(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: Scaffold(
        body: ClientHomeScreen(
          user: client(),
          news: service,
          activeWorkout: ActiveWorkoutController(FakeWorkoutService()),
          clientPlans: FakeBoughtPlans(),
          personalPlans: FakeOwnPlans(),
          exercises: FakeWorkoutExercises(),
          muscleGroups: FakeOptions(),
          equipmentTypes: FakeOptions(),
          health: FakeHealthService(),
          progress: FakeProgressService(),
          recommendations: FakeRecommendationService(),
          onEditProfile: () async {},
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

// The device shows server times in its own time zone, so the expected text is built the same way.
final shownTime = formatDateTime(DateTime.utc(2026, 12, 20, 10, 5));

void main() {
  testWidgets('home shows the three newest items with date, no ids', (
    tester,
  ) async {
    final service = FakeNewsService([
      for (var id = 5; id >= 1; id--) listItem(id, 'Vijest $id'),
    ]);

    await pumpHome(tester, service);

    expect(find.text('Najnovije vijesti'), findsOneWidget);
    expect(service.pageSizes, [3]);
    expect(find.text('Vijest 5'), findsOneWidget);
    expect(find.text('Vijest 3'), findsOneWidget);
    expect(find.text('Vijest 2'), findsNothing);
    expect(find.text(shownTime), findsNWidgets(3));
    expect(find.byType(NewsImage), findsNWidgets(3));
    expect(find.text('Sve vijesti'), findsOneWidget);
  });

  testWidgets('an item opens its details with the full text and the author', (
    tester,
  ) async {
    final service = FakeNewsService([listItem(5, 'Vijest 5')]);
    await pumpHome(tester, service);

    await tester.tap(find.text('Vijest 5'));
    await tester.pumpAndSettle();

    expect(service.detailCalls, [5]);
    expect(find.text('Puni tekst Vijest 5'), findsOneWidget);
    expect(find.text('$shownTime · Adnan Begić'), findsOneWidget);
    expect(find.byIcon(Icons.arrow_back), findsOneWidget);
    expect(find.byIcon(Icons.close), findsOneWidget);

    await tester.tap(find.byIcon(Icons.arrow_back));
    await tester.pumpAndSettle();
    expect(find.text('Najnovije vijesti'), findsOneWidget);
  });

  testWidgets('"Sve vijesti" opens the full list that loads more pages', (
    tester,
  ) async {
    final service = FakeNewsService([
      for (var id = 15; id >= 1; id--) listItem(id, 'Vijest $id'),
    ]);
    await pumpHome(tester, service);

    await tester.tap(find.text('Sve vijesti'));
    await tester.pumpAndSettle();

    expect(find.byType(NewsListPage), findsOneWidget);
    expect(service.pages.last, 1);
    expect(find.text('Učitaj još'), findsNothing);

    await tester.scrollUntilVisible(
      find.text('Učitaj još'),
      400,
      scrollable: find.byType(Scrollable).last,
    );
    await tester.tap(find.text('Učitaj još'));
    await tester.pumpAndSettle();

    expect(service.pages.last, 2);
    await tester.scrollUntilVisible(
      find.text('Vijest 1'),
      400,
      scrollable: find.byType(Scrollable).last,
    );
    expect(find.text('Vijest 1'), findsOneWidget);
    expect(find.text('Učitaj još'), findsNothing);
  });

  testWidgets('an empty list and a server error are said in words', (
    tester,
  ) async {
    final newsRefresh = find.descendant(
      of: find.byType(LatestNewsSection),
      matching: find.byIcon(Icons.refresh),
    );
    final service = FakeNewsService([]);
    await pumpHome(tester, service);
    expect(find.text('Još nema vijesti.'), findsOneWidget);
    expect(find.text('Sve vijesti'), findsNothing);

    service
      ..items = [listItem(1, 'Vijest 1')]
      ..failure = const ApiException('Vijesti trenutno nisu dostupne.');
    await tester.tap(newsRefresh);
    await tester.pumpAndSettle();
    expect(find.text('Vijesti trenutno nisu dostupne.'), findsOneWidget);

    service.failure = null;
    await tester.tap(newsRefresh);
    await tester.pumpAndSettle();
    expect(find.text('Vijest 1'), findsOneWidget);
  });

  testWidgets('a details page that fails offers a retry with the message', (
    tester,
  ) async {
    final service = FakeNewsService([listItem(5, 'Vijest 5')])
      ..detailsFailure = const ApiException('Vijest nije pronađena.');
    await pumpHome(tester, service);

    await tester.tap(find.text('Vijest 5'));
    await tester.pumpAndSettle();
    expect(find.text('Vijest nije pronađena.'), findsOneWidget);

    service.detailsFailure = null;
    await tester.tap(find.text('Pokušaj ponovo'));
    await tester.pumpAndSettle();
    expect(find.text('Puni tekst Vijest 5'), findsOneWidget);
  });
}
