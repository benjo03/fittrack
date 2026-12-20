import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// A row of the list of the client's own plans. [id] is only for calls.
class PersonalPlanListItem {
  const PersonalPlanListItem({
    required this.id,
    required this.name,
    required this.splitTypeName,
    required this.workoutCount,
    required this.createdAt,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory PersonalPlanListItem.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'id': final int id,
          'name': final String name,
          'splitTypeName': final String splitTypeName,
          'workoutCount': final int workoutCount,
          'createdAt': final String createdAt,
        } =>
          PersonalPlanListItem(
            id: id,
            name: name,
            splitTypeName: splitTypeName,
            workoutCount: workoutCount,
            createdAt: parseServerTime(createdAt),
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final int id;
  final String name;
  final String splitTypeName;
  final int workoutCount;
  final DateTime createdAt;
}
