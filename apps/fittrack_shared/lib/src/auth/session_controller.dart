import 'dart:io';

import 'package:flutter/foundation.dart';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../models/auth_response.dart';
import '../models/user.dart';
import 'auth_service.dart';
import 'token_storage.dart';

enum SessionStatus { restoring, signedOut, signedIn }

/// Who is signed in. Each application states which roles may use it.
class SessionController extends ChangeNotifier {
  SessionController({
    required this._client,
    required this._authService,
    required this._storage,
    required this._allowedRoles,
    required this._roleRefusedMessage,
  }) {
    _client.onUnauthorized = _expire;
  }

  static const expiredMessage = 'Sesija je istekla. Prijavite se ponovo.';
  static const loggedOutMessage = 'Uspješno ste se odjavili.';
  static const passwordChangedSignInMessage =
      'Lozinka je promijenjena. Prijavite se ponovo.';
  static const logoutUnconfirmedMessage =
      'Odjavljeni ste na ovom uređaju, ali server nije potvrdio odjavu.';
  static const readFailedMessage =
      'Spremljenu prijavu nije moguće pročitati. Prijavite se ponovo.';
  static const storageFailedMessage =
      'Prijavu nije moguće sačuvati na ovom uređaju. Pokušajte ponovo.';

  static const clearFailedMessage =
      'Odjavljeni ste, ali spremljenu prijavu nije moguće obrisati s ovog '
      'uređaja.';

  final ApiClient _client;
  final AuthService _authService;
  final TokenStorage _storage;
  final Set<String> _allowedRoles;
  final String _roleRefusedMessage;

  SessionStatus _status = SessionStatus.restoring;
  User? _user;
  String? _notice;

  SessionStatus get status => _status;

  User? get user => _user;

  /// Returns the pending message for the user, at most once.
  String? takeNotice() {
    final notice = _notice;
    _notice = null;
    return notice;
  }

  /// Continues the session of a previous run, if the server still accepts it.
  Future<void> restore() async {
    final String? token;
    try {
      token = await _storage.read();
    } on TokenStorageException catch (error) {
      debugPrint(
        'Reading the stored session failed: ${error.cause.runtimeType}',
      );
      _signOut(readFailedMessage);
      return;
    }
    if (token == null) {
      _signOut();
      return;
    }

    _client.token = token;
    try {
      final user = await _authService.currentUser();
      if (_allowedRoles.contains(user.role)) {
        _signIn(user, 'Dobro došli, ${user.firstName}.');
      } else {
        _client.token = null;
        await _clearStorage();
        _signOut(_roleRefusedMessage);
      }
    } on ApiException catch (error) {
      // A 401 is already handled by _expire. Otherwise the token is kept for
      // the next start.
      if (error.statusCode != HttpStatus.unauthorized) {
        _client.token = null;
        _signOut(error.message);
      }
    }
  }

  /// Throws [ApiException] when the credentials or the role are refused.
  Future<void> login(String username, String password) async {
    final response = await _authService.login(username.trim(), password);
    await _adopt(response, 'Dobro došli, ${response.user.firstName}.');
  }

  /// Signs in with the account that [send] creates. Throws [ApiException].
  Future<void> register(Future<AuthResponse> Function() send) async {
    final response = await send();
    await _adopt(
      response,
      'Nalog je kreiran. Dobro došli, ${response.user.firstName}.',
    );
  }

  /// Reads the signed in user again. Throws [ApiException].
  Future<void> refreshUser() async {
    final user = await _authService.currentUser();
    if (_status != SessionStatus.signedIn) {
      return;
    }
    _user = user;
    notifyListeners();
  }

  /// Takes over a changed profile that the server answered with.
  void updateUser(User user) {
    if (_status != SessionStatus.signedIn) {
      return;
    }
    _user = user;
    notifyListeners();
  }

  /// A password change ends every session of the account and answers with a
  /// new token for this one. When that token cannot be kept on the device, the
  /// user is signed out with a message, because the old token no longer works.
  Future<void> adoptRenewedToken(AuthResponse response) async {
    try {
      await _storage.write(response.token);
    } on TokenStorageException catch (error) {
      debugPrint('Storing the session failed: ${error.cause.runtimeType}');
      _client.token = null;
      _signOut(passwordChangedSignInMessage);
      return;
    }
    _client.token = response.token;
    _user = response.user;
    notifyListeners();
  }

  Future<void> _adopt(AuthResponse response, String notice) async {
    // The token is dropped without calling logout, which would also end the
    // user's sessions on other devices.
    if (!_allowedRoles.contains(response.user.role)) {
      throw ApiException(_roleRefusedMessage);
    }

    try {
      await _storage.write(response.token);
    } on TokenStorageException catch (error) {
      debugPrint('Storing the session failed: ${error.cause.runtimeType}');
      throw const ApiException(storageFailedMessage);
    }
    _client.token = response.token;
    _signIn(response.user, notice);
  }

  Future<void> logout() async {
    var message = loggedOutMessage;
    try {
      await _authService.logout();
    } on ApiException catch (error) {
      // 401 means the token is already unusable, which is what logout wants.
      if (error.statusCode != HttpStatus.unauthorized) {
        message = logoutUnconfirmedMessage;
      }
    }
    _client.token = null;
    if (!await _clearStorage()) {
      message = clearFailedMessage;
    }
    _signOut(message);
  }

  Future<void> _expire() async {
    _signOut(expiredMessage);
    await _clearStorage();
  }

  /// False when the stored token could not be deleted. Signing out goes on, so
  /// the user is never left on a screen that no longer works.
  Future<bool> _clearStorage() async {
    try {
      await _storage.clear();
      return true;
    } on TokenStorageException catch (error) {
      debugPrint(
        'Deleting the stored session failed: ${error.cause.runtimeType}',
      );
      return false;
    }
  }

  void _signIn(User user, String notice) {
    _user = user;
    _status = SessionStatus.signedIn;
    _notice = notice;
    notifyListeners();
  }

  void _signOut([String? notice]) {
    _user = null;
    _status = SessionStatus.signedOut;
    _notice = notice;
    notifyListeners();
  }
}
