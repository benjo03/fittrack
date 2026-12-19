import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import 'api_exception.dart';

/// JSON calls to the API with the bearer token and one place for 401 handling.
class ApiClient {
  ApiClient({
    required String baseUrl,
    http.Client? httpClient,
    this.timeout = const Duration(seconds: 15),
  }) : _baseUrl = baseUrl.endsWith('/')
           ? baseUrl.substring(0, baseUrl.length - 1)
           : baseUrl,
       _http = httpClient ?? http.Client();

  /// Set with `--dart-define=API_BASE_URL=...`, empty when it was left out.
  static const configuredBaseUrl = String.fromEnvironment('API_BASE_URL');

  final String _baseUrl;
  final http.Client _http;
  final Duration timeout;

  String? token;

  /// Called once when the server rejects the current token.
  void Function()? onUnauthorized;

  Future<Map<String, dynamic>> getObject(String path) async =>
      _asObject(await _send('GET', path));

  Future<Map<String, dynamic>> postObject(
    String path,
    Map<String, dynamic> body,
  ) async => _asObject(await _send('POST', path, body: body));

  Future<Map<String, dynamic>> putObject(
    String path,
    Map<String, dynamic> body,
  ) async => _asObject(await _send('PUT', path, body: body));

  /// For endpoints that answer without content.
  Future<void> post(String path, [Map<String, dynamic>? body]) =>
      _send('POST', path, body: body);

  Future<void> delete(String path) => _send('DELETE', path);

  Future<String> _send(
    String method,
    String path, {
    Map<String, dynamic>? body,
  }) async {
    final sentToken = token;
    final request = http.Request(method, Uri.parse('$_baseUrl$path'));
    request.headers['Accept'] = 'application/json';
    if (sentToken != null) {
      request.headers['Authorization'] = 'Bearer $sentToken';
    }
    if (body != null) {
      request.headers['Content-Type'] = 'application/json; charset=utf-8';
      request.body = jsonEncode(body);
    }

    final http.Response response;
    try {
      response = await _http
          .send(request)
          .then(http.Response.fromStream)
          .timeout(timeout);
    } on TimeoutException {
      throw const ApiException(ApiException.unreachableMessage);
    } on SocketException {
      throw const ApiException(ApiException.unreachableMessage);
    } on http.ClientException {
      throw const ApiException(ApiException.unreachableMessage);
    }

    final responseBody = utf8.decode(response.bodyBytes, allowMalformed: true);
    if (response.statusCode >= 200 && response.statusCode < 300) {
      return responseBody;
    }

    // Parallel calls can all fail with 401; only the first one still matches.
    if (response.statusCode == HttpStatus.unauthorized &&
        sentToken != null &&
        sentToken == token) {
      token = null;
      onUnauthorized?.call();
    }

    throw ApiException.fromResponse(response.statusCode, responseBody);
  }

  Map<String, dynamic> _asObject(String body) {
    try {
      final decoded = jsonDecode(body);
      if (decoded is Map<String, dynamic>) {
        return decoded;
      }
    } on FormatException {
      throw const ApiException(ApiException.genericMessage);
    }
    throw const ApiException(ApiException.genericMessage);
  }
}
