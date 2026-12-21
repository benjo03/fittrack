import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../profile/profile_service.dart';

/// The photo of the signed in user in a circle, or their initials when there is
/// none. The bytes come from the service cache and are decoded at the size they
/// are shown.
class UserAvatar extends StatefulWidget {
  const UserAvatar({
    super.key,
    required this.service,
    required this.imageUrl,
    required this.initials,
    required this.size,
  });

  final ProfileService service;
  final String? imageUrl;
  final String initials;
  final double size;

  @override
  State<UserAvatar> createState() => _UserAvatarState();
}

class _UserAvatarState extends State<UserAvatar> {
  Future<Uint8List>? _bytes;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(UserAvatar oldWidget) {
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
    final theme = Theme.of(context);
    final pixelRatio = MediaQuery.devicePixelRatioOf(context);
    final initials = CircleAvatar(
      radius: widget.size / 2,
      child: Text(widget.initials, style: theme.textTheme.headlineSmall),
    );

    return SizedBox.square(
      dimension: widget.size,
      child: FutureBuilder<Uint8List>(
        future: _bytes,
        builder: (context, snapshot) {
          final bytes = snapshot.data;
          if (bytes == null || bytes.isEmpty) {
            return initials;
          }
          return ClipOval(
            child: Image.memory(
              bytes,
              fit: BoxFit.cover,
              cacheWidth: (widget.size * pixelRatio).round(),
              gaplessPlayback: true,
              errorBuilder: (_, _, _) => initials,
            ),
          );
        },
      ),
    );
  }
}
