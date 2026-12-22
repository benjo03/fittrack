import '../api/api_client.dart';
import 'recommendation.dart';

/// The calorie recommendation of a client.
class RecommendationService {
  const RecommendationService(this._client);

  static const path = '/recommendations/current';

  final ApiClient _client;

  Future<Recommendation> current() async =>
      Recommendation.fromJson(await _client.getObject(path));
}
