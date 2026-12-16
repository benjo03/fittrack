import '../api/api_client.dart';
import '../models/auth_response.dart';
import '../models/user.dart';

class AuthService {
  const AuthService(this._client);

  final ApiClient _client;

  Future<AuthResponse> login(String username, String password) async =>
      AuthResponse.fromJson(
        await _client.postObject('/auth/login', {
          'username': username,
          'password': password,
        }),
      );

  Future<User> currentUser() async =>
      User.fromJson(await _client.getObject('/users/me'));

  Future<void> logout() => _client.post('/auth/logout');
}
