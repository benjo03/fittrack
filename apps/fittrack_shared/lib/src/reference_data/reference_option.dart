/// A reference item as a dropdown needs it: the id to send and the name to show.
class ReferenceOption {
  const ReferenceOption({required this.id, required this.name});

  factory ReferenceOption.fromJson(Map<String, dynamic> json) =>
      ReferenceOption(id: json['id'] as int, name: json['name'] as String);

  /// Used only in calls to the API, never shown.
  final int id;
  final String name;
}
