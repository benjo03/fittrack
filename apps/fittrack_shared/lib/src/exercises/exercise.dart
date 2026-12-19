/// An exercise as the API returns it.
class Exercise {
  const Exercise({
    required this.id,
    required this.name,
    required this.muscleGroupId,
    required this.muscleGroupName,
    required this.equipmentTypeId,
    required this.equipmentTypeName,
    required this.description,
    required this.imageUrl,
    required this.isCustom,
    required this.canEdit,
    required this.planUsageCount,
  });

  factory Exercise.fromJson(Map<String, dynamic> json) => Exercise(
    id: json['id'] as int,
    name: json['name'] as String,
    muscleGroupId: json['muscleGroupId'] as int,
    muscleGroupName: json['muscleGroupName'] as String,
    equipmentTypeId: json['equipmentTypeId'] as int,
    equipmentTypeName: json['equipmentTypeName'] as String,
    description: json['description'] as String?,
    imageUrl: json['imageUrl'] as String?,
    isCustom: json['isCustom'] as bool,
    canEdit: json['canEdit'] as bool,
    planUsageCount: json['planUsageCount'] as int,
  );

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
  final int muscleGroupId;
  final String muscleGroupName;
  final int equipmentTypeId;
  final String equipmentTypeName;
  final String? description;

  /// A path on the API that changes when the image is replaced.
  final String? imageUrl;
  final bool isCustom;

  /// Whether the signed-in user may change or delete the exercise.
  final bool canEdit;

  /// How many plans contain the exercise; it cannot be deleted while above zero.
  final int planUsageCount;

  bool get isInUse => planUsageCount > 0;
}
