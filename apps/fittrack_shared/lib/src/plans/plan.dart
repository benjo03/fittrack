import '../exercises/exercise.dart';
import 'plan_limits.dart';
import 'set_types.dart';

/// A row of the trainer's own plan list.
class PlanListItem {
  const PlanListItem({
    required this.id,
    required this.name,
    required this.splitTypeName,
    required this.durationWeeks,
    required this.price,
    required this.isPublished,
    required this.workoutCount,
    required this.activeClientCount,
    this.averageRating,
    this.reviewCount = 0,
  });

  factory PlanListItem.fromJson(Map<String, dynamic> json) => PlanListItem(
    id: json['id'] as int,
    name: json['name'] as String,
    splitTypeName: json['splitTypeName'] as String,
    durationWeeks: json['durationWeeks'] as int,
    price: (json['price'] as num).toDouble(),
    isPublished: json['isPublished'] as bool,
    workoutCount: json['workoutCount'] as int,
    activeClientCount: json['activeClientCount'] as int,
    averageRating: (json['averageRating'] as num?)?.toDouble(),
    reviewCount: json['reviewCount'] as int? ?? 0,
  );

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
  final String splitTypeName;
  final int durationWeeks;
  final double price;
  final bool isPublished;
  final int workoutCount;

  /// Open purchases; the plan cannot be deleted while above zero.
  final int activeClientCount;

  /// Null while nobody has rated the plan.
  final double? averageRating;
  final int reviewCount;

  bool get isInUse => activeClientCount > 0;

  PlanListItem withPublished(bool value) => PlanListItem(
    id: id,
    name: name,
    splitTypeName: splitTypeName,
    durationWeeks: durationWeeks,
    price: price,
    isPublished: value,
    workoutCount: workoutCount,
    activeClientCount: activeClientCount,
    averageRating: averageRating,
    reviewCount: reviewCount,
  );
}

/// One set of an exercise in the editor. [id] is null until the server knows it.
class PlanSetDraft {
  PlanSetDraft({
    this.id,
    this.setType = SetTypes.normal,
    this.targetReps,
    this.targetRepsMax,
    this.targetRir,
    this.isUnilateral = false,
  });

  factory PlanSetDraft.fromJson(Map<String, dynamic> json) => PlanSetDraft(
    id: json['id'] as int,
    setType: json['setType'] as String,
    targetReps: json['targetReps'] as int,
    targetRepsMax: json['targetRepsMax'] as int?,
    targetRir: json['targetRir'] as int?,
    isUnilateral: json['isUnilateral'] as bool,
  );

  /// Identifies the widget of the set while it moves in the list.
  final Object key = Object();
  final int? id;
  String setType;

  /// The lower rep limit; alone it is a fixed number of reps.
  int? targetReps;

  /// The optional upper rep limit; null means a fixed number.
  int? targetRepsMax;
  int? targetRir;
  bool isUnilateral;

  bool get isWarmUp => setType == SetTypes.warmUp;

  /// A new set that starts as a copy of this one, for "add a set".
  PlanSetDraft copyAsNew() => PlanSetDraft(
    setType: setType,
    targetReps: targetReps,
    targetRepsMax: targetRepsMax,
    targetRir: targetRir,
    isUnilateral: isUnilateral,
  );

  Map<String, dynamic> toJson() => {
    if (id != null) 'id': id,
    'setType': setType,
    'targetReps': targetReps,
    'targetRepsMax': targetRepsMax,
    'targetRir': targetRir,
    'isUnilateral': isUnilateral,
  };
}

/// One exercise of a workout in the editor, with what the editor shows of it.
class PlanExerciseDraft {
  PlanExerciseDraft({
    this.id,
    required this.exerciseId,
    required this.exerciseName,
    required this.muscleGroupName,
    required this.imageUrl,
    List<PlanSetDraft>? sets,
  }) : sets = sets ?? [PlanSetDraft(targetReps: defaultReps)];

  factory PlanExerciseDraft.fromJson(Map<String, dynamic> json) =>
      PlanExerciseDraft(
        id: json['id'] as int,
        exerciseId: json['exerciseId'] as int,
        exerciseName: json['exerciseName'] as String,
        muscleGroupName: json['muscleGroupName'] as String,
        imageUrl: json['exerciseImageUrl'] as String?,
        sets: (json['sets'] as List)
            .cast<Map<String, dynamic>>()
            .map(PlanSetDraft.fromJson)
            .toList(),
      );

  /// The reps of a set that was just added.
  static const defaultReps = 10;

  final Object key = Object();
  final int? id;
  final int exerciseId;
  final String exerciseName;
  final String muscleGroupName;
  final String? imageUrl;
  final List<PlanSetDraft> sets;

  bool get isAllUnilateral =>
      sets.isNotEmpty && sets.every((set) => set.isUnilateral);

  /// The same row of the plan with another exercise; the sets and their
  /// targets stay.
  PlanExerciseDraft replacedWith(Exercise exercise) => PlanExerciseDraft(
    id: id,
    exerciseId: exercise.id,
    exerciseName: exercise.name,
    muscleGroupName: exercise.muscleGroupName,
    imageUrl: exercise.imageUrl,
    sets: sets,
  );

  void setAllUnilateral(bool value) {
    for (final set in sets) {
      set.isUnilateral = value;
    }
  }

  Map<String, dynamic> toJson() => {
    if (id != null) 'id': id,
    'exerciseId': exerciseId,
    'sets': [for (final set in sets) set.toJson()],
  };
}

/// One workout of a plan in the editor.
class PlanWorkoutDraft {
  PlanWorkoutDraft({
    this.id,
    this.name = '',
    List<PlanExerciseDraft>? exercises,
  }) : exercises = exercises ?? [];

  factory PlanWorkoutDraft.fromJson(Map<String, dynamic> json) =>
      PlanWorkoutDraft(
        id: json['id'] as int,
        name: json['name'] as String,
        exercises: (json['exercises'] as List? ?? const [])
            .cast<Map<String, dynamic>>()
            .map(PlanExerciseDraft.fromJson)
            .toList(),
      );

  final Object key = Object();
  final int? id;
  String name;
  final List<PlanExerciseDraft> exercises;

  Map<String, dynamic> toJson() => {
    if (id != null) 'id': id,
    'name': name.trim(),
    'exercises': [for (final exercise in exercises) exercise.toJson()],
  };
}

/// A whole plan as the owner sees and edits it. The position in each list is
/// the order, so no order is stored or sent.
class PlanDraft {
  PlanDraft({
    this.id,
    this.name = '',
    this.description = '',
    this.splitTypeId,
    this.durationWeeks,
    this.price,
    this.isPublished = false,
    this.isPersonal = false,
    this.isContentOnly = false,
    List<PlanWorkoutDraft>? workouts,
  }) : workouts = workouts ?? [PlanWorkoutDraft()];

  /// [isPersonal] marks a client's own plan, whose response has no weeks, price
  /// or publishing.
  factory PlanDraft.fromJson(
    Map<String, dynamic> json, {
    bool isPersonal = false,
  }) => PlanDraft(
    id: json['id'] as int,
    name: json['name'] as String,
    description: json['description'] as String? ?? '',
    splitTypeId: json['splitTypeId'] as int,
    durationWeeks: isPersonal ? null : json['durationWeeks'] as int,
    price: isPersonal ? null : (json['price'] as num).toDouble(),
    isPublished: !isPersonal && json['isPublished'] as bool,
    isPersonal: isPersonal,
    workouts: (json['workouts'] as List)
        .cast<Map<String, dynamic>>()
        .map(PlanWorkoutDraft.fromJson)
        .toList(),
  );

  /// The content of a client's copy: the plan's name, for the reader only, and
  /// its workouts.
  factory PlanDraft.fromContentJson(Map<String, dynamic> json) => PlanDraft(
    name: json['planName'] as String,
    isContentOnly: true,
    workouts: (json['workouts'] as List)
        .cast<Map<String, dynamic>>()
        .map(PlanWorkoutDraft.fromJson)
        .toList(),
  );

  final int? id;
  String name;
  String description;
  int? splitTypeId;
  int? durationWeeks;
  double? price;
  final bool isPublished;

  /// A client's own plan: no weeks, price or publishing.
  final bool isPersonal;

  /// A client's copy edited by the trainer: only the workouts are shown and sent.
  final bool isContentOnly;
  final List<PlanWorkoutDraft> workouts;

  bool get canAddWorkout => workouts.length < PlanLimits.maxWorkouts;

  Map<String, dynamic> toJson() => {
    if (!isContentOnly) ...{
      'name': name.trim(),
      'description': description.trim().isEmpty ? null : description.trim(),
      'splitTypeId': splitTypeId,
      if (!isPersonal) ...{'durationWeeks': durationWeeks, 'price': price},
    },
    'workouts': [for (final workout in workouts) workout.toJson()],
  };
}
