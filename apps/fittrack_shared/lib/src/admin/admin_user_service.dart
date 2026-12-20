import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'admin_user.dart';

/// The admin calls for managing other users.
class AdminUserService {
  const AdminUserService(this._client);

  static const path = '/users';

  final ApiClient _client;

  /// [role] is one of `AppRoles`; null lists every role.
  Future<PagedResult<AdminUser>> list({
    required int page,
    required int pageSize,
    String search = '',
    String? role,
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (search.trim().isNotEmpty) 'search': search.trim(),
        'role': ?role,
      },
    ).query;
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, AdminUser.fromJson);
  }

  Future<AdminUser> update(
    int id, {
    required String firstName,
    required String lastName,
    required String email,
    String? phoneNumber,
    String? bio,
  }) async => AdminUser.fromJson(
    await _client.putObject('$path/$id', {
      'firstName': firstName,
      'lastName': lastName,
      'email': email,
      'phoneNumber': phoneNumber,
      'bio': bio,
    }),
  );

  Future<void> changePassword(
    int id, {
    required String newPassword,
    required String confirmPassword,
  }) => _client.put('$path/$id/password', {
    'newPassword': newPassword,
    'confirmPassword': confirmPassword,
  });

  Future<AdminUser> setActive(int id, {required bool isActive}) async =>
      AdminUser.fromJson(
        await _client.postObject(
          '$path/$id/${isActive ? 'activate' : 'deactivate'}',
          const {},
        ),
      );
}
