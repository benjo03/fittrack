import '../formatting/date_format.dart';

/// Revenue by month and trainer, with the totals of all its rows.
class RevenueReport {
  const RevenueReport({
    required this.rows,
    required this.totalRevenue,
    required this.totalSoldPlans,
    required this.generatedAt,
  });

  final List<RevenueReportRow> rows;
  final double totalRevenue;
  final int totalSoldPlans;

  /// When the server computed the numbers.
  final DateTime generatedAt;
}

class RevenueReportRow {
  const RevenueReportRow({
    required this.year,
    required this.month,
    required this.trainerName,
    required this.revenue,
    required this.soldPlans,
  });

  factory RevenueReportRow.fromJson(Map<String, dynamic> json) =>
      RevenueReportRow(
        year: json['year'] as int,
        month: json['month'] as int,
        trainerName: json['trainerName'] as String,
        revenue: (json['revenue'] as num).toDouble(),
        soldPlans: json['soldPlans'] as int,
      );

  final int year;
  final int month;
  final String trainerName;
  final double revenue;
  final int soldPlans;
}

/// What every client did in a period, with the totals of all its rows.
class UserActivityReport {
  const UserActivityReport({
    required this.rows,
    required this.totalCompletedWorkouts,
    required this.totalHealthLogs,
    required this.totalPlansInPeriod,
    required this.generatedAt,
  });

  final List<UserActivityRow> rows;
  final int totalCompletedWorkouts;
  final int totalHealthLogs;
  final int totalPlansInPeriod;
  final DateTime generatedAt;
}

class UserActivityRow {
  const UserActivityRow({
    required this.clientName,
    required this.username,
    required this.isActive,
    required this.completedWorkouts,
    required this.healthLogs,
    required this.plansInPeriod,
  });

  factory UserActivityRow.fromJson(Map<String, dynamic> json) =>
      UserActivityRow(
        clientName: json['clientName'] as String,
        username: json['username'] as String,
        isActive: json['isActive'] as bool,
        completedWorkouts: json['completedWorkouts'] as int,
        healthLogs: json['healthLogs'] as int,
        plansInPeriod: json['plansInPeriod'] as int,
      );

  final String clientName;
  final String username;
  final bool isActive;
  final int completedWorkouts;
  final int healthLogs;
  final int plansInPeriod;
}

/// Reads the `generatedAt` of a report response.
DateTime reportTime(Map<String, dynamic> json) =>
    parseServerTime(json['generatedAt'] as String);
