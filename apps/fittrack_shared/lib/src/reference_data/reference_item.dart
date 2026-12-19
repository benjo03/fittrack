/// A muscle group, equipment type or split type.
class ReferenceItem {
  const ReferenceItem({
    required this.id,
    required this.name,
    required this.usageCount,
  });

  factory ReferenceItem.fromJson(Map<String, dynamic> json) => ReferenceItem(
    id: json['id'] as int,
    name: json['name'] as String,
    usageCount: json['usageCount'] as int,
  );

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;

  /// How many records use the item; it cannot be deleted while this is above zero.
  final int usageCount;

  bool get isInUse => usageCount > 0;
}
