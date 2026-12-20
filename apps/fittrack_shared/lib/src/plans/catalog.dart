import 'set_types.dart';

/// The sort orders of the catalog, equal to the API's `PlanSort`.
enum PlanSort {
  newest('Newest', 'Najnoviji'),
  rating('Rating', 'Najbolje ocijenjeni'),
  priceAscending('PriceAscending', 'Cijena: od najniže'),
  priceDescending('PriceDescending', 'Cijena: od najviše');

  const PlanSort(this.apiValue, this.label);

  final String apiValue;
  final String label;
}

/// What the client typed into the catalog filters. A null value does not filter.
class CatalogFilter {
  const CatalogFilter({
    this.search = '',
    this.splitTypeId,
    this.minWeeks,
    this.maxWeeks,
    this.minPrice,
    this.maxPrice,
    this.trainerId,
    this.sort = PlanSort.newest,
  });

  final String search;
  final int? splitTypeId;
  final int? minWeeks;
  final int? maxWeeks;
  final double? minPrice;
  final double? maxPrice;
  final int? trainerId;
  final PlanSort sort;

  /// True when the filter sheet has something set (search and sort are
  /// separate controls).
  bool get hasSheetFilters =>
      splitTypeId != null ||
      minWeeks != null ||
      maxWeeks != null ||
      minPrice != null ||
      maxPrice != null;

  CatalogFilter copyWith({
    String? search,
    PlanSort? sort,
    bool clearSheetFilters = false,
  }) => CatalogFilter(
    search: search ?? this.search,
    splitTypeId: clearSheetFilters ? null : splitTypeId,
    minWeeks: clearSheetFilters ? null : minWeeks,
    maxWeeks: clearSheetFilters ? null : maxWeeks,
    minPrice: clearSheetFilters ? null : minPrice,
    maxPrice: clearSheetFilters ? null : maxPrice,
    trainerId: trainerId,
    sort: sort ?? this.sort,
  );

  /// The same search and sort with the sheet values replaced.
  CatalogFilter withSheetFilters({
    int? splitTypeId,
    int? minWeeks,
    int? maxWeeks,
    double? minPrice,
    double? maxPrice,
  }) => CatalogFilter(
    search: search,
    splitTypeId: splitTypeId,
    minWeeks: minWeeks,
    maxWeeks: maxWeeks,
    minPrice: minPrice,
    maxPrice: maxPrice,
    trainerId: trainerId,
    sort: sort,
  );

  Map<String, String> toQuery({required int page, required int pageSize}) => {
    'page': '$page',
    'pageSize': '$pageSize',
    if (search.trim().isNotEmpty) 'search': search.trim(),
    if (splitTypeId != null) 'splitTypeId': '$splitTypeId',
    if (minWeeks != null) 'minWeeks': '$minWeeks',
    if (maxWeeks != null) 'maxWeeks': '$maxWeeks',
    if (minPrice != null) 'minPrice': '$minPrice',
    if (maxPrice != null) 'maxPrice': '$maxPrice',
    if (trainerId != null) 'trainerId': '$trainerId',
    'sort': sort.apiValue,
  };
}

/// A card of the client catalog.
class CatalogPlan {
  const CatalogPlan({
    required this.id,
    required this.name,
    required this.description,
    required this.splitTypeName,
    required this.durationWeeks,
    required this.price,
    required this.trainerId,
    required this.trainerName,
    required this.workoutCount,
    required this.averageRating,
    required this.reviewCount,
    this.isPaid = false,
  });

  factory CatalogPlan.fromJson(Map<String, dynamic> json) => CatalogPlan(
    id: json['id'] as int,
    name: json['name'] as String,
    description: json['description'] as String?,
    splitTypeName: json['splitTypeName'] as String,
    durationWeeks: json['durationWeeks'] as int,
    price: (json['price'] as num).toDouble(),
    trainerId: json['trainerId'] as int,
    trainerName: json['trainerName'] as String,
    workoutCount: json['workoutCount'] as int,
    averageRating: (json['averageRating'] as num?)?.toDouble(),
    reviewCount: json['reviewCount'] as int,
    isPaid: json['isPaid'] as bool,
  );

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
  final String? description;
  final String splitTypeName;
  final int durationWeeks;
  final double price;

  /// Used only in calls to the API, never shown.
  final int trainerId;
  final String trainerName;
  final int workoutCount;
  final double? averageRating;
  final int reviewCount;

  /// True when the client has paid an open purchase of this plan.
  final bool isPaid;
}

/// One set as a client may see it. The API sends sets only to the owner of the
/// plan and to the admin, so a client's details have none.
class PlanDetailsSet {
  const PlanDetailsSet({
    required this.isWarmUp,
    required this.targetReps,
    required this.targetRepsMax,
    required this.targetRir,
  });

  final bool isWarmUp;
  final int targetReps;
  final int? targetRepsMax;
  final int? targetRir;
}

class PlanDetailsExercise {
  const PlanDetailsExercise({
    required this.name,
    required this.muscleGroupName,
    required this.imageUrl,
    required this.sets,
  });

  factory PlanDetailsExercise.fromJson(Map<String, dynamic> json) =>
      PlanDetailsExercise(
        name: json['exerciseName'] as String,
        muscleGroupName: json['muscleGroupName'] as String,
        imageUrl: json['exerciseImageUrl'] as String?,
        sets: (json['sets'] as List?)
            ?.cast<Map<String, dynamic>>()
            .map(
              (set) => PlanDetailsSet(
                isWarmUp: set['setType'] == SetTypes.warmUp,
                targetReps: set['targetReps'] as int,
                targetRepsMax: set['targetRepsMax'] as int?,
                targetRir: set['targetRir'] as int?,
              ),
            )
            .toList(),
      );

  final String name;
  final String muscleGroupName;
  final String? imageUrl;

  /// Null in the preview a client gets.
  final List<PlanDetailsSet>? sets;
}

class PlanDetailsWorkout {
  const PlanDetailsWorkout({required this.name, required this.exercises});

  factory PlanDetailsWorkout.fromJson(Map<String, dynamic> json) =>
      PlanDetailsWorkout(
        name: json['name'] as String,
        exercises: (json['exercises'] as List? ?? const [])
            .cast<Map<String, dynamic>>()
            .map(PlanDetailsExercise.fromJson)
            .toList(),
      );

  final String name;
  final List<PlanDetailsExercise> exercises;
}

/// A plan as the details page shows it.
class PlanDetails {
  const PlanDetails({
    required this.name,
    required this.description,
    required this.splitTypeName,
    required this.durationWeeks,
    required this.price,
    required this.trainerId,
    required this.trainerName,
    required this.averageRating,
    required this.reviewCount,
    this.isPaid = false,
    required this.workouts,
  });

  factory PlanDetails.fromJson(Map<String, dynamic> json) => PlanDetails(
    name: json['name'] as String,
    description: json['description'] as String?,
    splitTypeName: json['splitTypeName'] as String,
    durationWeeks: json['durationWeeks'] as int,
    price: (json['price'] as num).toDouble(),
    trainerId: json['trainerId'] as int,
    trainerName: json['trainerName'] as String,
    averageRating: (json['averageRating'] as num?)?.toDouble(),
    reviewCount: json['reviewCount'] as int,
    isPaid: json['isPaid'] as bool,
    workouts: (json['workouts'] as List)
        .cast<Map<String, dynamic>>()
        .map(PlanDetailsWorkout.fromJson)
        .toList(),
  );

  final String name;
  final String? description;
  final String splitTypeName;
  final int durationWeeks;
  final double price;

  /// Used only in calls to the API, never shown.
  final int trainerId;
  final String trainerName;
  final double? averageRating;
  final int reviewCount;

  /// True when the client has paid an open purchase of this plan.
  final bool isPaid;
  final List<PlanDetailsWorkout> workouts;
}

/// The public profile of a trainer.
class TrainerProfile {
  const TrainerProfile({
    required this.name,
    required this.bio,
    required this.averageRating,
    required this.reviewCount,
    required this.publishedPlanCount,
  });

  factory TrainerProfile.fromJson(Map<String, dynamic> json) => TrainerProfile(
    name: json['name'] as String,
    bio: json['bio'] as String?,
    averageRating: (json['averageRating'] as num?)?.toDouble(),
    reviewCount: json['reviewCount'] as int,
    publishedPlanCount: json['publishedPlanCount'] as int,
  );

  final String name;
  final String? bio;
  final double? averageRating;
  final int reviewCount;
  final int publishedPlanCount;
}
