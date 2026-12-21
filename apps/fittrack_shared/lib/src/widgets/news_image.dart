import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../news/news_service.dart';

/// The image of a news item at a fixed [width] and [height], or a placeholder
/// when it has none. The bytes come from the service cache and are decoded at
/// the size they are shown.
class NewsImage extends StatefulWidget {
  const NewsImage({
    super.key,
    required this.service,
    required this.imageUrl,
    required this.width,
    required this.height,
  });

  final NewsService service;
  final String? imageUrl;
  final double width;
  final double height;

  @override
  State<NewsImage> createState() => _NewsImageState();
}

class _NewsImageState extends State<NewsImage> {
  Future<Uint8List>? _bytes;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(NewsImage oldWidget) {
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
      child: Icon(Icons.newspaper_outlined, color: scheme.outline),
    );

    return ClipRRect(
      borderRadius: BorderRadius.circular(8),
      child: SizedBox(
        width: widget.width,
        height: widget.height,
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
              cacheWidth: (widget.width * pixelRatio).round(),
              errorBuilder: (_, _, _) => placeholder,
            );
          },
        ),
      ),
    );
  }
}
