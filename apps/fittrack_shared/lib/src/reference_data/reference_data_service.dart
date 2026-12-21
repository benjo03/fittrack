import '../api/api_client.dart';
import '../api/paged_result.dart';
import 'reference_item.dart';
import 'reference_option.dart';

/// The calls for one kind of reference data, for example `/muscle-groups`.
class ReferenceDataService {
  static const splitTypesPath = '/split-types';
  static const muscleGroupsPath = '/muscle-groups';
  static const equipmentTypesPath = '/equipment-types';

  const ReferenceDataService(this._client, this._path);

  final ApiClient _client;
  final String _path;

  Future<PagedResult<ReferenceItem>> list({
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
    final json = await _client.getObject('$_path?$query');
    return PagedResult.fromJson(json, ReferenceItem.fromJson);
  }

  /// Every item, for dropdowns. The API caches this list.
  Future<List<ReferenceOption>> listAll() async =>
      (await _client.getList('$_path/all'))
          .map(ReferenceOption.fromJson)
          .toList();

  Future<ReferenceItem> create(String name) async =>
      ReferenceItem.fromJson(await _client.postObject(_path, {'name': name}));

  Future<ReferenceItem> update(int id, String name) async =>
      ReferenceItem.fromJson(
        await _client.putObject('$_path/$id', {'name': name}),
      );

  Future<void> delete(int id) => _client.delete('$_path/$id');
}
