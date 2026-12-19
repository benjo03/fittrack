import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../exercises/exercise_service.dart';

/// The image of an exercise, or a placeholder when it has none. The bytes come
/// from the service cache and are decoded at the size they are shown.
class ExerciseImage extends StatefulWidget {
  const ExerciseImage({
    super.key,
    required this.service,
    required this.imageUrl,
    required this.size,
  });

  final ExerciseService service;
  final String? imageUrl;
  final double size;

  @override
  State<ExerciseImage> createState() => _ExerciseImageState();
}

class _ExerciseImageState extends State<ExerciseImage> {
  Future<Uint8List>? _bytes;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(ExerciseImage oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.imageUrl != widget.imageUrl) {
      _load();
    }
  }

  void _load() {
    final url = widget.imageUrl;
    _bytes = url == null ? null : widget.service.imageBytes(url);
  }

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final pixelRatio = MediaQuery.devicePixelRatioOf(context);
    final placeholder = ColoredBox(
      color: scheme.surfaceContainerHighest,
      child: Icon(Icons.fitness_center, color: scheme.outline),
    );

    return ClipRRect(
      borderRadius: BorderRadius.circular(8),
      child: SizedBox.square(
        dimension: widget.size,
        child: FutureBuilder<Uint8List>(
          future: _bytes,
          builder: (context, snapshot) {
            final bytes = snapshot.data;
            if (bytes == null || bytes.isEmpty) {
              return placeholder;
            }
            return Image.memory(
              bytes,
              fit: BoxFit.cover,
              cacheWidth: (widget.size * pixelRatio).round(),
              errorBuilder: (_, _, _) => placeholder,
            );
          },
        ),
      ),
    );
  }
}
