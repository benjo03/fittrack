import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// A confirmed plan of a client, with how far it is.
class TrainerClientPlan {
  const TrainerClientPlan({
    required this.clientPlanId,
    required this.planName,
    required this.startDate,
    required this.endDate,
    required this.day,
    required this.totalDays,
    required this.completedWorkoutCount,
  });

  factory TrainerClientPlan.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'clientPlanId': final int clientPlanId,
          'planName': final String planName,
          'startDate': final String startDate,
          'endDate': final String endDate,
          'day': final int day,
          'totalDays': final int totalDays,
          'completedWorkoutCount': final int completedWorkoutCount,
        } =>
          TrainerClientPlan(
            clientPlanId: clientPlanId,
            planName: planName,
            startDate: parseApiDate(startDate),
            endDate: parseApiDate(endDate),
            day: day,
            totalDays: totalDays,
            completedWorkoutCount: completedWorkoutCount,
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  /// Used only in calls to the API, never shown.
  final int clientPlanId;
  final String planName;
  final DateTime startDate;
  final DateTime endDate;
  final int day;
  final int totalDays;
  final int completedWorkoutCount;
}

/// A client of the signed in trainer.
class TrainerClient {
  const TrainerClient({
    required this.clientId,
    required this.clientName,
    required this.plans,
    required this.unreadMessageCount,
    this.latestWeightKg,
    this.latestWeightDate,
    this.weightChangeKg,
  });

  factory TrainerClient.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'clientId': final int clientId,
      'clientName': final String clientName,
      'plans': final List<dynamic> plans,
      'unreadMessageCount': final int unreadMessageCount,
    } =>
      TrainerClient(
        clientId: clientId,
        clientName: clientName,
        plans: plans
            .cast<Map<String, dynamic>>()
            .map(TrainerClientPlan.fromJson)
            .toList(),
        unreadMessageCount: unreadMessageCount,
        latestWeightKg: (json['latestWeightKg'] as num?)?.toDouble(),
        latestWeightDate: switch (json['latestWeightDate']) {
          final String date => parseApiDate(date),
          _ => null,
        },
        weightChangeKg: (json['weightChangeKg'] as num?)?.toDouble(),
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  /// Used only in calls to the API, never shown.
  final int clientId;
  final String clientName;
  final List<TrainerClientPlan> plans;
  final int unreadMessageCount;

  /// Null until the client has entered a weight.
  final double? latestWeightKg;
  final DateTime? latestWeightDate;

  /// Against the first entry of the last 30 days; null without an earlier one.
  final double? weightChangeKg;
}
