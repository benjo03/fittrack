import 'dart:convert';

/// A failed API call with a message that can be shown to the user.
class ApiException implements Exception {
  const ApiException(
    this.message, {
    this.statusCode,
    this.fieldErrors = const {},
  });

  /// Reads a ProblemDetails body. `detail` is more specific than `title`.
  factory ApiException.fromResponse(int statusCode, String body) {
    final problem = _tryDecode(body);
    if (problem == null) {
      return ApiException(genericMessage, statusCode: statusCode);
    }

    final errors = problem['errors'];
    final fieldErrors = <String, List<String>>{
      if (errors is Map<String, dynamic>)
        for (final entry in errors.entries)
          if (entry.value is List)
            entry.key: (entry.value as List).whereType<String>().toList(),
    };
    final message = problem['detail'] ?? problem['title'];

    return ApiException(
      message is String ? message : genericMessage,
      statusCode: statusCode,
      fieldErrors: fieldErrors,
    );
  }

  static const unreachableMessage =
      'Server nije dostupan. Provjerite vezu i pokušajte ponovo.';
  static const genericMessage = 'Došlo je do greške. Pokušajte ponovo.';

  final String message;
  final int? statusCode;
  final Map<String, List<String>> fieldErrors;

  static Map<String, dynamic>? _tryDecode(String body) {
    try {
      final decoded = jsonDecode(body);
      return decoded is Map<String, dynamic> ? decoded : null;
    } on FormatException {
      return null;
    }
  }

  @override
  String toString() => 'ApiException($statusCode): $message';
}
