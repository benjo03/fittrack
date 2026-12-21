import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart';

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

  /// The address of the API without a trailing slash, for the live connection.
  String get baseUrl => _baseUrl;

  String? token;

  /// Called once when the server rejects the current token.
  void Function()? onUnauthorized;

  Future<Map<String, dynamic>> getObject(String path) async =>
      _asObject(await _sendJson('GET', path));

  /// For an endpoint that answers 204 without a body when there is nothing.
  Future<Map<String, dynamic>?> getOptionalObject(String path) async {
    final body = await _sendJson('GET', path);
    return body.trim().isEmpty ? null : _asObject(body);
  }

  Future<List<Map<String, dynamic>>> getList(String path) async {
    try {
      final decoded = jsonDecode(await _sendJson('GET', path));
      if (decoded is List) {
        return decoded.cast<Map<String, dynamic>>();
      }
    } on FormatException {
      throw const ApiException(ApiException.genericMessage);
    }
    throw const ApiException(ApiException.genericMessage);
  }

  /// The raw bytes of a file, for example an image that needs the token.
  Future<Uint8List> getBytes(String path) async {
    final request = http.Request('GET', Uri.parse('$_baseUrl$path'));
    return (await _execute(request)).bodyBytes;
  }

  Future<Map<String, dynamic>> postObject(
    String path,
    Map<String, dynamic> body,
  ) async => _asObject(await _sendJson('POST', path, body: body));

  Future<Map<String, dynamic>> putObject(
    String path,
    Map<String, dynamic> body,
  ) async => _asObject(await _sendJson('PUT', path, body: body));

  /// Sends one file as a multipart form field and returns the JSON answer.
  Future<Map<String, dynamic>> postFile(
    String path, {
    required String field,
    required String fileName,
    required String contentType,
    required List<int> bytes,
  }) async {
    final request = http.MultipartRequest('POST', Uri.parse('$_baseUrl$path'))
      ..files.add(
        http.MultipartFile.fromBytes(
          field,
          bytes,
          filename: fileName,
          contentType: MediaType.parse(contentType),
        ),
      );
    final response = await _execute(request);
    return _asObject(utf8.decode(response.bodyBytes, allowMalformed: true));
  }

  /// For endpoints that answer without content.
  Future<void> post(String path, [Map<String, dynamic>? body]) =>
      _sendJson('POST', path, body: body);

  /// For endpoints that answer without content.
  Future<void> put(String path, Map<String, dynamic> body) =>
      _sendJson('PUT', path, body: body);

  Future<void> delete(String path) => _sendJson('DELETE', path);

  /// For a DELETE that answers with the changed object.
  Future<Map<String, dynamic>> deleteObject(String path) async =>
      _asObject(await _sendJson('DELETE', path));

  Future<String> _sendJson(
    String method,
    String path, {
    Map<String, dynamic>? body,
  }) async {
    final request = http.Request(method, Uri.parse('$_baseUrl$path'));
    request.headers['Accept'] = 'application/json';
    if (body != null) {
      request.headers['Content-Type'] = 'application/json; charset=utf-8';
      request.body = jsonEncode(body);
    }
    final response = await _execute(request);
    return utf8.decode(response.bodyBytes, allowMalformed: true);
  }

  /// Adds the token, sends the request and turns a failure into an
  /// [ApiException]. A 401 for the current token logs the user out once.
  Future<http.Response> _execute(http.BaseRequest request) async {
    final sentToken = token;
    if (sentToken != null) {
      request.headers['Authorization'] = 'Bearer $sentToken';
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

    if (response.statusCode >= 200 && response.statusCode < 300) {
      return response;
    }

    // Parallel calls can all fail with 401; only the first one still matches.
    if (response.statusCode == HttpStatus.unauthorized &&
        sentToken != null &&
        sentToken == token) {
      token = null;
      onUnauthorized?.call();
    }

    throw ApiException.fromResponse(
      response.statusCode,
      utf8.decode(response.bodyBytes, allowMalformed: true),
    );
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
