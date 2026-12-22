import '../api/api_exception.dart';

/// Equal to the API's `RecommendationStatus`.
abstract final class RecommendationStatuses {
  static const ready = 'Ready';
  static const profileIncomplete = 'ProfileIncomplete';
  static const noWeight = 'NoWeight';
}

/// Equal to the API's `RecommenderPhase`.
abstract final class RecommenderPhases {
  static const formula = 'HarrisBenedict';
  static const model = 'DataDriven';

  static String label(String phase) => phase == model
      ? 'Model na osnovu vaših podataka'
      : 'Formula (Harris-Benedict)';
}

/// The profile fields the server can report as missing.
abstract final class ProfileFields {
  static String label(String field) => switch (field) {
    'gender' => 'spol',
    'dateOfBirth' => 'datum rođenja',
    'heightCm' => 'visina',
    _ => field,
  };
}

class RecommendationFactor {
  const RecommendationFactor({required this.text, required this.kcal});

  final String text;

  /// Positive when the factor raises the estimate.
  final int kcal;
}

/// The calorie recommendation of the signed in client. The numbers are present
/// only when [status] is [RecommendationStatuses.ready].
class Recommendation {
  const Recommendation({
    required this.status,
    this.missingFields = const [],
    this.recommendedCalories,
    this.maintenanceCalories,
    this.phase,
    this.explanation,
    this.factors = const [],
  });

  factory Recommendation.fromJson(Map<String, dynamic> json) => switch (json) {
    {
      'status': final String status,
      'missingFields': final List<dynamic> missing,
      'factors': final List<dynamic> factors,
    } =>
      Recommendation(
        status: status,
        missingFields: missing.whereType<String>().toList(),
        recommendedCalories: json['recommendedCalories'] as int?,
        maintenanceCalories: json['maintenanceCalories'] as int?,
        phase: json['phase'] as String?,
        explanation: json['explanation'] as String?,
        factors: [
          for (final factor in factors)
            switch (factor) {
              {'text': final String text, 'kcal': final int kcal} =>
                RecommendationFactor(text: text, kcal: kcal),
              _ => throw const ApiException(ApiException.genericMessage),
            },
        ],
      ),
    _ => throw const ApiException(ApiException.genericMessage),
  };

  final String status;
  final List<String> missingFields;
  final int? recommendedCalories;
  final int? maintenanceCalories;
  final String? phase;
  final String? explanation;
  final List<RecommendationFactor> factors;

  /// The two "target date is not realistic" sentences of the API's
  /// `RecommenderMessages`. The server sends them only inside [explanation].
  static final _goalWarningPattern = RegExp(
    r'Ciljni datum nije realan'
    r'(?: uz siguran tempo\. Realniji datum je \d{2}\.\d{2}\.\d{4}\.'
    r'|: uz najmanji siguran unos se ciljna težina ne može '
    r'dostići samo ishranom\.)',
  );

  /// The sentence of [explanation] that warns about the target date, if any.
  String? get goalWarning =>
      _goalWarningPattern.firstMatch(explanation ?? '')?.group(0);

  /// [explanation] without [goalWarning].
  String? get explanationDetails => explanation
      ?.replaceFirst(_goalWarningPattern, '')
      .replaceAll('  ', ' ')
      .trim();
}
