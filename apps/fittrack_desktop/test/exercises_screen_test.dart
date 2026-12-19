import 'dart:typed_data';

import 'package:fittrack_desktop/screens/exercises_screen.dart';
import 'package:fittrack_desktop/screens/image_picker.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

Exercise exercise(
  int id,
  String name, {
  int muscleGroupId = 1,
  String muscleGroupName = 'Noge',
  int planUsageCount = 0,
  bool canEdit = true,
}) => Exercise(
  id: id,
  name: name,
  muscleGroupId: muscleGroupId,
  muscleGroupName: muscleGroupName,
  equipmentTypeId: 1,
  equipmentTypeName: 'Šipka',
  description: null,
  imageUrl: null,
  isCustom: false,
  canEdit: canEdit,
  planUsageCount: planUsageCount,
);

class FakeExerciseService extends ExerciseService {
  FakeExerciseService() : super(ApiClient(baseUrl: 'http://api.test'));

  final items = <Exercise>[
    exercise(3, 'Čučanj', planUsageCount: 2),
    exercise(2, 'Veslanje', muscleGroupId: 2, muscleGroupName: 'Leđa'),
    exercise(1, 'Tuđa vježba', canEdit: false),
  ];
  final filters = <ExerciseFilter>[];
  final created = <String>[];
  final updated = <String>[];
  final uploaded = <String>[];
  final deleted = <int>[];
  ApiException? uploadFailure;

  @override
  Future<PagedResult<Exercise>> list({
    required int page,
    required int pageSize,
    ExerciseFilter filter = const ExerciseFilter(),
  }) async {
    filters.add(filter);
    final found = items
        .where(
          (item) =>
              item.name.toLowerCase().contains(filter.search.toLowerCase()) &&
              (filter.muscleGroupId == null ||
                  item.muscleGroupId == filter.muscleGroupId),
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
  Future<Exercise> create({
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async {
    created.add(name);
    final item = exercise(9, name);
    items.insert(0, item);
    return item;
  }

  @override
  Future<Exercise> update(
    int id, {
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async {
    updated.add(name);
    return exercise(id, name);
  }

  @override
  Future<Exercise> uploadImage(
    int id, {
    required String fileName,
    required List<int> bytes,
  }) async {
    final failure = uploadFailure;
    if (failure != null) {
      uploadFailure = null;
      throw failure;
    }
    uploaded.add(fileName);
    return exercise(id, 'Nova');
  }

  @override
  Future<void> delete(int id) async {
    deleted.add(id);
    items.removeWhere((item) => item.id == id);
  }

  @override
  Future<Uint8List> imageBytes(String imageUrl) async => Uint8List(0);
}

class FakeOptions extends ReferenceDataService {
  FakeOptions(this.options)
    : super(ApiClient(baseUrl: 'http://api.test'), '/x');

  final List<ReferenceOption> options;

  @override
  Future<List<ReferenceOption>> listAll() async => options;
}

const _muscles = [
  ReferenceOption(id: 1, name: 'Noge'),
  ReferenceOption(id: 2, name: 'Leđa'),
];
const _equipment = [ReferenceOption(id: 1, name: 'Šipka')];

Future<FakeExerciseService> pumpScreen(
  WidgetTester tester, {
  List<ReferenceOption> muscles = _muscles,
  int? initialMuscleGroupId,
  ImagePicker? pickImage,
}) async {
  final service = FakeExerciseService();
  tester.view.physicalSize = const Size(1400, 1000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      locale: AppLocalization.locale,
      supportedLocales: AppLocalization.supportedLocales,
      localizationsDelegates: AppLocalization.delegates,
      home: ExercisesScreen(
        service: service,
        muscleGroups: FakeOptions(muscles),
        equipmentTypes: FakeOptions(_equipment),
        initialMuscleGroupId: initialMuscleGroupId,
        pickImage: pickImage ?? () async => null,
      ),
    ),
  );
  await tester.pumpAndSettle();
  return service;
}

Future<void> chooseOption(
  WidgetTester tester,
  String label,
  String name,
) async {
  await tester.tap(find.text(label).last);
  await tester.pumpAndSettle();
  await tester.tap(find.text(name).last);
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('lists the exercises with muscle group and equipment, no ids', (
    tester,
  ) async {
    await pumpScreen(tester);

    expect(find.text('Čučanj'), findsOneWidget);
    expect(find.text('Noge · Šipka'), findsNWidgets(2));
    expect(find.text('Leđa · Šipka'), findsOneWidget);
    expect(find.textContaining('9'), findsNothing);
  });

  testWidgets('delete is disabled with the reason, edit follows canEdit', (
    tester,
  ) async {
    await pumpScreen(tester);

    final deletes = tester
        .widgetList<IconButton>(
          find.widgetWithIcon(IconButton, Icons.delete_outline),
        )
        .toList();
    final edits = tester
        .widgetList<IconButton>(
          find.widgetWithIcon(IconButton, Icons.edit_outlined),
        )
        .toList();

    expect(deletes[0].onPressed, isNull);
    expect(
      deletes[0].tooltip,
      'Brisanje nije moguće: vježba se koristi u planovima (broj planova: 2).',
    );
    expect(deletes[1].onPressed, isNotNull);
    expect(deletes[2].onPressed, isNull);
    expect(edits[2].onPressed, isNull);
    expect(edits[2].tooltip, 'Ovu vježbu ne možete mijenjati.');
  });

  testWidgets(
    'adding is disabled with a reason when there are no muscle groups',
    (tester) async {
      await pumpScreen(tester, muscles: const []);

      final button = tester.widget<FilledButton>(
        find.ancestor(
          of: find.text('Dodaj vježbu'),
          matching: find.byType(FilledButton),
        ),
      );

      expect(button.onPressed, isNull);
      expect(
        find.byTooltip('Prvo dodajte barem jednu mišićnu grupu.'),
        findsOneWidget,
      );
    },
  );

  testWidgets('search and the muscle group filter go to the server', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await chooseOption(tester, 'Sve mišićne grupe', 'Leđa');
    expect(service.filters.last.muscleGroupId, 2);
    expect(find.text('Veslanje'), findsOneWidget);
    expect(find.text('Čučanj'), findsNothing);

    await tester.enterText(find.byType(TextField), 'ves');
    await tester.pump(const Duration(milliseconds: 400));
    await tester.pumpAndSettle();
    expect(service.filters.last.search, 'ves');
  });

  testWidgets('a filter given on opening is applied and shown by name', (
    tester,
  ) async {
    final service = await pumpScreen(tester, initialMuscleGroupId: 2);

    expect(service.filters.first.muscleGroupId, 2);
    expect(find.text('Leđa'), findsOneWidget);
    expect(find.text('Veslanje'), findsOneWidget);
    expect(find.text('Čučanj'), findsNothing);
  });

  testWidgets('delete asks for confirmation and then deletes', (tester) async {
    final service = await pumpScreen(tester);
    final delete = find.widgetWithIcon(IconButton, Icons.delete_outline);

    await tester.tap(delete.at(1));
    await tester.pumpAndSettle();
    expect(find.textContaining('Da li ste sigurni'), findsOneWidget);
    await tester.tap(find.text('Obriši'));
    await tester.pumpAndSettle();

    expect(service.deleted, [2]);
    expect(find.text('Vježba „Veslanje” je obrisana.'), findsOneWidget);
  });

  testWidgets('the form shows messages under the fields and sends nothing', (
    tester,
  ) async {
    final service = await pumpScreen(tester);

    await tester.tap(find.text('Dodaj vježbu'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();

    expect(find.text(ExerciseValidators.nameRequiredMessage), findsOneWidget);
    expect(find.text(ExerciseValidators.muscleGroupMessage), findsOneWidget);
    expect(find.text(ExerciseValidators.equipmentTypeMessage), findsOneWidget);
    expect(service.created, isEmpty);

    await tester.enterText(find.byType(TextFormField).first, 'A');
    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();
    expect(find.text(ExerciseValidators.nameMessage), findsOneWidget);
  });

  testWidgets('a new exercise with an image returns to the list on top', (
    tester,
  ) async {
    final service = await pumpScreen(
      tester,
      pickImage: () async =>
          PickedImage(name: 'cucanj.png', bytes: Uint8List.fromList([1, 2])),
    );

    await tester.tap(find.text('Dodaj vježbu'));
    await tester.pumpAndSettle();
    expect(find.byIcon(Icons.arrow_back), findsOneWidget);
    expect(find.byIcon(Icons.close), findsOneWidget);

    await tester.enterText(find.byType(TextFormField).first, 'Nova vježba');
    await chooseOption(tester, 'Mišićna grupa', 'Noge');
    await chooseOption(tester, 'Oprema', 'Šipka');
    await tester.tap(find.text('Odaberi sliku'));
    await tester.pumpAndSettle();
    expect(find.text('cucanj.png'), findsOneWidget);

    await tester.tap(find.text('Sačuvaj'));
    await tester.pumpAndSettle();

    expect(service.created, ['Nova vježba']);
    expect(service.uploaded, ['cucanj.png']);
    expect(find.text('Vježba „Nova” je dodana.'), findsOneWidget);
    expect(find.text('Vježbe'), findsOneWidget);
    final first = tester.getTopLeft(find.byKey(const ValueKey('exercise-9')));
    final second = tester.getTopLeft(find.byKey(const ValueKey('exercise-3')));
    expect(first.dy, lessThan(second.dy));
  });

  testWidgets(
    'a refused image is shown under the picker and a retry does not add twice',
    (tester) async {
      final service = await pumpScreen(
        tester,
        pickImage: () async =>
            PickedImage(name: 'velika.png', bytes: Uint8List.fromList([1])),
      );
      service.uploadFailure = const ApiException(
        'Slika može imati najviše 5 MB.',
        statusCode: 400,
        fieldErrors: {
          'file': ['Slika može imati najviše 5 MB.'],
        },
      );

      await tester.tap(find.text('Dodaj vježbu'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField).first, 'Nova vježba');
      await chooseOption(tester, 'Mišićna grupa', 'Noge');
      await chooseOption(tester, 'Oprema', 'Šipka');
      await tester.tap(find.text('Odaberi sliku'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(find.text('Slika može imati najviše 5 MB.'), findsOneWidget);
      expect(find.text('Sačuvaj'), findsOneWidget);

      await tester.tap(find.text('Sačuvaj'));
      await tester.pumpAndSettle();

      expect(service.created, ['Nova vježba']);
      expect(service.updated, ['Nova vježba']);
      expect(service.uploaded, ['velika.png']);
    },
  );
}
