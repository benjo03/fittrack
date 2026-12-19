/// The texts of one reference data screen. `{name}` and `{count}` are replaced
/// by the item name and the number of records that use it.
class ReferenceDataLabels {
  const ReferenceDataLabels({
    required this.path,
    required this.title,
    required this.addButton,
    required this.newTitle,
    required this.editTitle,
    required this.usageColumn,
    required this.usedInReason,
    required this.created,
    required this.updated,
    required this.deleted,
    required this.deleteTitle,
    required this.deleteMessage,
  });

  static const muscleGroups = ReferenceDataLabels(
    path: '/muscle-groups',
    title: 'Mišićne grupe',
    addButton: 'Dodaj mišićnu grupu',
    newTitle: 'Nova mišićna grupa',
    editTitle: 'Izmjena mišićne grupe',
    usageColumn: 'Broj vježbi',
    usedInReason:
        'Brisanje nije moguće: mišićna grupa se koristi u vježbama '
        '(broj vježbi: {count}).',
    created: 'Mišićna grupa „{name}” je dodana.',
    updated: 'Mišićna grupa „{name}” je izmijenjena.',
    deleted: 'Mišićna grupa „{name}” je obrisana.',
    deleteTitle: 'Brisanje mišićne grupe',
    deleteMessage:
        'Da li ste sigurni da želite obrisati mišićnu grupu „{name}”?',
  );

  static const equipmentTypes = ReferenceDataLabels(
    path: '/equipment-types',
    title: 'Oprema',
    addButton: 'Dodaj opremu',
    newTitle: 'Nova oprema',
    editTitle: 'Izmjena opreme',
    usageColumn: 'Broj vježbi',
    usedInReason:
        'Brisanje nije moguće: oprema se koristi u vježbama '
        '(broj vježbi: {count}).',
    created: 'Oprema „{name}” je dodana.',
    updated: 'Oprema „{name}” je izmijenjena.',
    deleted: 'Oprema „{name}” je obrisana.',
    deleteTitle: 'Brisanje opreme',
    deleteMessage: 'Da li ste sigurni da želite obrisati opremu „{name}”?',
  );

  static const splitTypes = ReferenceDataLabels(
    path: '/split-types',
    title: 'Tipovi splita',
    addButton: 'Dodaj tip splita',
    newTitle: 'Novi tip splita',
    editTitle: 'Izmjena tipa splita',
    usageColumn: 'Broj planova',
    usedInReason:
        'Brisanje nije moguće: tip splita se koristi u planovima '
        '(broj planova: {count}).',
    created: 'Tip splita „{name}” je dodan.',
    updated: 'Tip splita „{name}” je izmijenjen.',
    deleted: 'Tip splita „{name}” je obrisan.',
    deleteTitle: 'Brisanje tipa splita',
    deleteMessage: 'Da li ste sigurni da želite obrisati tip splita „{name}”?',
  );

  /// The API route of the reference data.
  final String path;
  final String title;
  final String addButton;
  final String newTitle;
  final String editTitle;
  final String usageColumn;
  final String usedInReason;
  final String created;
  final String updated;
  final String deleted;
  final String deleteTitle;
  final String deleteMessage;

  static String fill(String template, {String? name, int? count}) => template
      .replaceAll('{name}', name ?? '')
      .replaceAll('{count}', '${count ?? ''}');
}
