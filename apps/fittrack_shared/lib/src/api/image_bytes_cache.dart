import 'dart:typed_data';

import 'api_client.dart';

/// Loads images that need the token and keeps the most recent ones. The same
/// address is loaded once; a replaced image has a new address, so it is never
/// stale.
class ImageBytesCache {
  ImageBytesCache(this._client, {required this.maxEntries});

  final ApiClient _client;
  final int maxEntries;

  // A map literal keeps insertion order, which makes the oldest key the first.
  final _images = <String, Future<Uint8List>>{};

  Future<Uint8List> bytes(String imageUrl) {
    final cached = _images.remove(imageUrl);
    if (cached != null) {
      _images[imageUrl] = cached;
      return cached;
    }

    final loading = _client.getBytes(imageUrl);
    _images[imageUrl] = loading;
    // A failed load is not kept, so the next try asks the server again.
    loading.catchError((Object _) {
      _images.remove(imageUrl);
      return Uint8List(0);
    });
    while (_images.length > maxEntries) {
      _images.remove(_images.keys.first);
    }
    return loading;
  }
}
