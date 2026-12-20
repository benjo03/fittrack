import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'trainer_verification.dart';

/// The admin calls for verifying trainers.
class TrainerVerificationService {
  const TrainerVerificationService(this._client);

  static const path = '/trainer-verifications';

  final ApiClient _client;

  /// [status] is one of `TrainerVerificationStatuses`; null lists all.
  Future<PagedResult<TrainerVerification>> list({
    required int page,
    required int pageSize,
    String? status,
    String search = '',
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        'status': ?status,
        if (search.trim().isNotEmpty) 'search': search.trim(),
      },
    ).query;
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, TrainerVerification.fromJson);
  }

  /// Throws [ApiException]; 404 when the request does not exist.
  Future<TrainerVerification> details(int id) async =>
      TrainerVerification.fromJson(await _client.getObject('$path/$id'));

  Future<TrainerVerification> verify(int id) async =>
      TrainerVerification.fromJson(
        await _client.postObject('$path/$id/verify', const {}),
      );

  Future<TrainerVerification> reject(int id, String reason) async =>
      TrainerVerification.fromJson(
        await _client.postObject('$path/$id/reject', {'reason': reason}),
      );
}
