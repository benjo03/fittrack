import 'package:fittrack_mobile/screens/client_health_log_page.dart';
import 'package:fittrack_mobile/screens/trainer_clients_screen.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'workout_fakes.dart';

class _FakeClients extends TrainerClientService {
  _FakeClients() : super(workoutClient);

  List<TrainerClient> clients = [_client];
  List<HealthLogEntry> logs = [];
  final searches = <String>[];

  static final _client = TrainerClient(
    clientId: 7,
    clientName: 'Emir Softić',
    unreadMessageCount: 2,
    latestWeightKg: 82.5,
    latestWeightDate: DateTime(2026, 12, 20),
    weightChangeKg: -1.5,
    plans: [
      TrainerClientPlan(
        clientPlanId: 31,
        planName: 'Plan snage',
        startDate: DateTime(2026, 12, 18),
        endDate: DateTime(2026, 12, 31),
        day: 3,
        totalDays: 14,
        completedWorkoutCount: 1,
      ),
    ],
  );

  PagedResult<T> _page<T>(List<T> items) => PagedResult(
    items: items,
    page: 1,
    pageSize: 20,
    totalCount: items.length,
    totalPages: 1,
  );

  @override
  Future<PagedResult<TrainerClient>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    searches.add(search);
    return _page(clients);
  }

  @override
  Future<TrainerClient> get(int clientId) async => clients.single;

  @override
  Future<PagedResult<HealthLogEntry>> healthLogs(
    int clientId, {
    required int page,
    required int pageSize,
    DateTime? from,
    DateTime? to,
  }) async => _page(logs);
}

class _FakeContent implements PlanStore {
  PlanDraft? saved;
  int? savedId;

  @override
  bool get isPersonal => false;

  @override
  bool get isContentOnly => true;

  @override
  Future<PlanDraft> get(int id) async => PlanDraft(
    name: 'Plan snage',
    isContentOnly: true,
    workouts: [
      PlanWorkoutDraft(
        id: 1,
        name: 'Dan A',
        exercises: [
          PlanExerciseDraft(
            id: 2,
            exerciseId: 3,
            exerciseName: 'Potisak',
            muscleGroupName: 'Grudi',
            imageUrl: null,
          ),
        ],
      ),
    ],
  );

  @override
  Future<PlanDraft> update(int id, PlanDraft plan) async {
    savedId = id;
    return saved = plan;
  }
}

class _FakeMuscleGroups extends ReferenceDataService {
  _FakeMuscleGroups() : super(workoutClient, '/x');

  @override
  Future<List<ReferenceOption>> listAll() async => const [];
}

void main() {
  late _FakeClients clients;
  late _FakeContent content;

  setUp(() {
    clients = _FakeClients();
    content = _FakeContent();
  });

  Future<void> pumpList(WidgetTester tester) async {
    await tester.pumpWidget(
      workoutApp(
        Scaffold(
          body: TrainerClientsScreen(
            clients: clients,
            content: content,
            exercises: FakeWorkoutExercises(),
            muscleGroups: _FakeMuscleGroups(),
            changes: ValueNotifier(0),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
  }

  testWidgets('the list shows progress, weight and unread messages', (
    tester,
  ) async {
    await pumpList(tester);

    expect(find.text('Emir Softić'), findsOneWidget);
    expect(find.text('Plan snage'), findsOneWidget);
    expect(find.text('Dan 3 od 14 · Završenih treninga: 1'), findsOneWidget);
    expect(
      find.text('Težina: 82,5 kg (20.12.2026.) · promjena -1,5 kg'),
      findsOneWidget,
    );
    expect(find.text('Nepročitane poruke: 2'), findsOneWidget);
  });

  testWidgets('searching asks the server and says when nobody matches', (
    tester,
  ) async {
    await pumpList(tester);
    clients.clients = [];

    await tester.enterText(find.byType(TextField), 'xyz');
    await tester.pump(const Duration(seconds: 1));
    await tester.pumpAndSettle();

    expect(clients.searches.last, 'xyz');
    expect(find.text('Nijedan klijent ne odgovara pretrazi.'), findsOneWidget);
  });

  testWidgets('the plan of a client is edited without the basic tab', (
    tester,
  ) async {
    await pumpList(tester);
    await tester.tap(find.text('Emir Softić'));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Uredi plan'));
    await tester.pumpAndSettle();

    expect(find.text('Izmjena plana klijenta'), findsOneWidget);
    expect(find.text('Osnovno'), findsNothing);
    expect(find.text('Naziv plana'), findsNothing);
    expect(
      find.textContaining('Izmjene su odmah vidljive klijentu.'),
      findsOneWidget,
    );

    await tester.tap(find.text('Sačuvaj plan'));
    await tester.pumpAndSettle();

    expect(content.savedId, 31);
    expect(content.saved!.toJson().keys, ['workouts']);
    expect(find.text('Plan klijenta je sačuvan.'), findsOneWidget);
  });

  testWidgets('the health log of a client is read only', (tester) async {
    clients.logs = [
      HealthLogEntry(
        id: 1,
        date: DateTime(2026, 12, 20),
        weightKg: 82.5,
        caloriesKcal: 2300,
      ),
    ];
    await tester.pumpWidget(
      workoutApp(
        ClientHealthLogPage(
          service: clients,
          clientId: 7,
          clientName: 'Emir Softić',
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('20.12.2026.'), findsOneWidget);
    expect(find.text('82,5 kg · 2300 kcal'), findsOneWidget);
    expect(find.byType(FloatingActionButton), findsNothing);
  });

  testWidgets('an empty health log says so', (tester) async {
    await tester.pumpWidget(
      workoutApp(
        ClientHealthLogPage(
          service: clients,
          clientId: 7,
          clientName: 'Emir Softić',
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Klijent još nema unosa.'), findsOneWidget);
  });
}
