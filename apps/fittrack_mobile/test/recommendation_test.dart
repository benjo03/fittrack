import 'package:fittrack_mobile/widgets/recommendation_card.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

Future<void> pumpCard(
  WidgetTester tester,
  FakeRecommendationService service, {
  Future<void> Function()? onEditProfile,
}) async {
  await tester.pumpWidget(
    workoutApp(
      Scaffold(
        body: SingleChildScrollView(
          child: RecommendationCard(
            service: service,
            onEditProfile: onEditProfile ?? () async {},
          ),
        ),
      ),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('shows the number, the explanation and the factors', (
    tester,
  ) async {
    final service = FakeRecommendationService(
      result: Recommendation.fromJson({
        'status': 'Ready',
        'missingFields': <String>[],
        'recommendedCalories': 2300,
        'maintenanceCalories': 2800,
        'phase': 'DataDriven',
        'explanation': 'Objašnjenje preporuke.',
        'factors': [
          {'text': 'Unos povećava procjenu.', 'kcal': 120},
          {'text': 'Dob smanjuje procjenu.', 'kcal': -40},
        ],
      }),
    );

    await pumpCard(tester, service);

    expect(find.text('2300 kcal dnevno'), findsOneWidget);
    expect(find.text('Procjena održavanja: 2800 kcal'), findsOneWidget);
    expect(find.text('Model na osnovu vaših podataka'), findsOneWidget);
    expect(find.text('Objašnjenje preporuke.'), findsOneWidget);
    expect(find.byIcon(Icons.arrow_upward), findsOneWidget);
    expect(find.byIcon(Icons.arrow_downward), findsOneWidget);
    expect(find.text(RecommendationCard.disclaimer), findsOneWidget);
    expect(find.byIcon(Icons.warning_amber_rounded), findsNothing);
  });

  const warnings = {
    'a later date':
        'Ciljni datum nije realan uz siguran tempo. '
        'Realniji datum je 14.03.2027.',
    'diet alone':
        'Ciljni datum nije realan: uz najmanji siguran unos se ciljna '
        'težina ne može dostići samo ishranom.',
  };

  for (final MapEntry(key: name, value: warning) in warnings.entries) {
    testWidgets('the date warning ($name) is a block under the number', (
      tester,
    ) async {
      final service = FakeRecommendationService(
        result: Recommendation(
          status: RecommendationStatuses.ready,
          recommendedCalories: 1500,
          maintenanceCalories: 1900,
          explanation: 'Uvod. $warning Preporuka ne ide ispod 1500 kcal.',
        ),
      );

      await pumpCard(tester, service);

      final message = find.text(warning);
      final icon = find.byIcon(Icons.warning_amber_rounded);
      expect(message, findsOneWidget);
      expect(icon, findsOneWidget);
      expect(
        find.text('Uvod. Preporuka ne ide ispod 1500 kcal.'),
        findsOneWidget,
      );
      expect(
        tester.getTopLeft(message).dy,
        greaterThan(tester.getTopLeft(find.text('1500 kcal dnevno')).dy),
      );
      expect(
        tester.getTopLeft(message).dy,
        lessThan(
          tester.getTopLeft(find.text('Procjena održavanja: 1900 kcal')).dy,
        ),
      );
      final colors = Theme.of(tester.element(message)).colorScheme;
      expect(tester.widget<Icon>(icon).color, colors.onErrorContainer);
      expect(
        tester
            .widget<Card>(
              find.ancestor(of: message, matching: find.byType(Card)).first,
            )
            .color,
        colors.errorContainer,
      );
    });
  }

  testWidgets('an incomplete profile names the fields and opens the form', (
    tester,
  ) async {
    final service = FakeRecommendationService(
      result: const Recommendation(
        status: RecommendationStatuses.profileIncomplete,
        missingFields: ['dateOfBirth', 'heightCm'],
      ),
    );
    var opened = 0;

    await pumpCard(tester, service, onEditProfile: () async => opened++);
    await tester.tap(find.text('Uredi profil'));
    await tester.pumpAndSettle();

    expect(
      find.text('Dopunite profil: datum rođenja, visina.'),
      findsOneWidget,
    );
    expect(opened, 1);
    expect(service.calls, 2);
    expect(find.textContaining('kcal'), findsNothing);
  });

  testWidgets('without a weight it asks for one', (tester) async {
    await pumpCard(tester, FakeRecommendationService());

    expect(
      find.text('Unesite bar jednu težinu u dnevnik zdravlja.'),
      findsOneWidget,
    );
    expect(find.textContaining('kcal'), findsNothing);
  });

  testWidgets('a failed load shows the message and can be retried', (
    tester,
  ) async {
    final service = FakeRecommendationService()
      ..failure = const ApiException('Server nije dostupan.');

    await pumpCard(tester, service);
    expect(find.text('Server nije dostupan.'), findsOneWidget);

    service.failure = null;
    await tester.tap(find.byTooltip('Osvježi preporuku'));
    await tester.pumpAndSettle();

    expect(find.text('Server nije dostupan.'), findsNothing);
    expect(service.calls, 2);
  });
}
