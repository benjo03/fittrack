import '../formatting/date_format.dart';

/// The admin dashboard: all-time totals, and the monthly revenue and best
/// trainers of the chosen period.
class Dashboard {
  const Dashboard({
    required this.totalRevenue,
    required this.activePlans,
    required this.trainers,
    required this.clients,
    required this.monthlyRevenue,
    required this.topTrainers,
    required this.generatedAt,
  });

  factory Dashboard.fromJson(Map<String, dynamic> json) => Dashboard(
    totalRevenue: (json['totalRevenue'] as num).toDouble(),
    activePlans: json['activePlans'] as int,
    trainers: json['trainers'] as int,
    clients: json['clients'] as int,
    monthlyRevenue: [
      for (final row in json['monthlyRevenue'] as List)
        MonthlyRevenue.fromJson(row as Map<String, dynamic>),
    ],
    topTrainers: [
      for (final row in json['topTrainers'] as List)
        TopTrainer.fromJson(row as Map<String, dynamic>),
    ],
    generatedAt: parseServerTime(json['generatedAt'] as String),
  );

  final double totalRevenue;
  final int activePlans;
  final int trainers;
  final int clients;

  /// Oldest month first, one entry for every month of the period.
  final List<MonthlyRevenue> monthlyRevenue;
  final List<TopTrainer> topTrainers;

  /// When the server computed the numbers.
  final DateTime generatedAt;
}

class MonthlyRevenue {
  const MonthlyRevenue({
    required this.year,
    required this.month,
    required this.revenue,
  });

  factory MonthlyRevenue.fromJson(Map<String, dynamic> json) => MonthlyRevenue(
    year: json['year'] as int,
    month: json['month'] as int,
    revenue: (json['revenue'] as num).toDouble(),
  );

  final int year;
  final int month;
  final double revenue;
}

class TopTrainer {
  const TopTrainer({
    required this.trainerName,
    required this.revenue,
    required this.soldPlans,
  });

  factory TopTrainer.fromJson(Map<String, dynamic> json) => TopTrainer(
    trainerName: json['trainerName'] as String,
    revenue: (json['revenue'] as num).toDouble(),
    soldPlans: json['soldPlans'] as int,
  );

  final String trainerName;
  final double revenue;
  final int soldPlans;
}
