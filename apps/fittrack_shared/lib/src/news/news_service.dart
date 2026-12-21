import 'dart:typed_data';

import '../api/api_client.dart';
import '../api/api_exception.dart';
import '../api/image_bytes_cache.dart';
import '../api/paged_result.dart';
import '../exercises/image_formats.dart';
import 'news_item.dart';

/// The calls for news ("Vijesti") and their images.
class NewsService {
  NewsService(this._client)
    : _imageCache = ImageBytesCache(_client, maxEntries: maxCachedImages);

  static const path = '/news';
  static const imageField = 'file';

  /// Cover images are larger than thumbnails, so fewer are kept.
  static const maxCachedImages = 30;

  final ApiClient _client;
  final ImageBytesCache _imageCache;

  Future<PagedResult<NewsListItem>> list({
    required int page,
    required int pageSize,
    String search = '',
  }) async {
    final query = Uri(
      queryParameters: {
        'page': '$page',
        'pageSize': '$pageSize',
        if (search.trim().isNotEmpty) 'search': search.trim(),
      },
    ).query;
    final json = await _client.getObject('$path?$query');
    return PagedResult.fromJson(json, NewsListItem.fromJson);
  }

  Future<NewsDetails> details(int id) async =>
      NewsDetails.fromJson(await _client.getObject('$path/$id'));

  Future<NewsDetails> create({
    required String title,
    required String content,
    required DateTime publishedAt,
  }) async => NewsDetails.fromJson(
    await _client.postObject(path, _body(title, content, publishedAt)),
  );

  Future<NewsDetails> update(
    int id, {
    required String title,
    required String content,
    required DateTime publishedAt,
  }) async => NewsDetails.fromJson(
    await _client.putObject('$path/$id', _body(title, content, publishedAt)),
  );

  Future<void> delete(int id) => _client.delete('$path/$id');

  /// Replaces the image of a news item. The extension decides the content type.
  Future<NewsDetails> uploadImage(
    int id, {
    required String fileName,
    required List<int> bytes,
  }) async {
    final contentType = ImageFormats.contentTypeOf(fileName);
    if (contentType == null) {
      throw const ApiException(ImageFormats.unsupportedMessage);
    }
    return NewsDetails.fromJson(
      await _client.postFile(
        '$path/$id/image',
        field: imageField,
        fileName: fileName,
        contentType: contentType,
        bytes: bytes,
      ),
    );
  }

  Future<Uint8List> imageBytes(String imageUrl) => _imageCache.bytes(imageUrl);

  /// The publish time leaves as UTC with a trailing Z, so the server never has
  /// to guess the time zone of the device that picked it.
  static Map<String, dynamic> _body(
    String title,
    String content,
    DateTime publishedAt,
  ) => {
    'title': title,
    'content': content,
    'publishedAt': publishedAt.toUtc().toIso8601String(),
  };
}
