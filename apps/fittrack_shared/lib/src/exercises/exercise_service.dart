import 'dart:typed_data';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../api/image_bytes_cache.dart';
import '../api/paged_result.dart';
import 'exercise.dart';
import 'image_formats.dart';

/// The filters of the exercise list. A null value does not filter.
class ExerciseFilter {
  const ExerciseFilter({
    this.search = '',
    this.muscleGroupId,
    this.equipmentTypeId,
  });

  final String search;
  final int? muscleGroupId;
  final int? equipmentTypeId;
}

/// The calls for exercises and their images.
class ExerciseService {
  ExerciseService(this._client)
    : _imageCache = ImageBytesCache(_client, maxEntries: maxCachedImages);

  static const path = '/exercises';
  static const imageField = 'file';

  /// Thumbnails are small, so this keeps a few hundred kilobytes at most.
  static const maxCachedImages = 100;

  final ApiClient _client;
  final ImageBytesCache _imageCache;

  Future<PagedResult<Exercise>> list({
    required int page,
    required int pageSize,
    ExerciseFilter filter = const ExerciseFilter(),
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (filter.search.trim().isNotEmpty) 'search': filter.search.trim(),
        if (filter.muscleGroupId != null)
          'muscleGroupId': '${filter.muscleGroupId}',
        if (filter.equipmentTypeId != null)
          'equipmentTypeId': '${filter.equipmentTypeId}',
      },
    ).query;
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, Exercise.fromJson);
  }

  Future<Exercise> create({
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async => Exercise.fromJson(
    await _client.postObject(
      path,
      _body(name, muscleGroupId, equipmentTypeId, description),
    ),
  );

  /// A custom exercise, visible only to its creator.
  Future<Exercise> createCustom({
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async => Exercise.fromJson(
    await _client.postObject(
      '$path/custom',
      _body(name, muscleGroupId, equipmentTypeId, description),
    ),
  );

  Future<Exercise> update(
    int id, {
    required String name,
    required int muscleGroupId,
    required int equipmentTypeId,
    String? description,
  }) async => Exercise.fromJson(
    await _client.putObject(
      '$path/$id',
      _body(name, muscleGroupId, equipmentTypeId, description),
    ),
  );

  Future<void> delete(int id) => _client.delete('$path/$id');

  /// Replaces the image of an exercise. The extension decides the content type.
  Future<Exercise> uploadImage(
    int id, {
    required String fileName,
    required List<int> bytes,
  }) async {
    final contentType = ImageFormats.contentTypeOf(fileName);
    if (contentType == null) {
      throw const ApiException(ImageFormats.unsupportedMessage);
    }
    return Exercise.fromJson(
      await _client.postFile(
        '$path/$id/image',
        field: imageField,
        fileName: fileName,
        contentType: contentType,
        bytes: bytes,
      ),
    );
  }

  /// The image bytes for an [Exercise.imageUrl]. The same address is loaded
  /// once; a replaced image has a new address, so it is never stale.
  Future<Uint8List> imageBytes(String imageUrl) => _imageCache.bytes(imageUrl);

  static Map<String, dynamic> _body(
    String name,
    int muscleGroupId,
    int equipmentTypeId,
    String? description,
  ) => {
    'name': name,
    'muscleGroupId': muscleGroupId,
    'equipmentTypeId': equipmentTypeId,
    'description': description,
  };
}
