import 'package:material_ui/material_ui.dart';

import '../notifications/notification_center.dart';

/// The bell with the number of unread notifications, kept live by [center].
class NotificationBell extends StatelessWidget {
  const NotificationBell({
    super.key,
    required this.center,
    required this.onPressed,
  });

  final NotificationCenter center;
  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: center,
      builder: (context, _) {
        final count = center.unreadCount;
        return IconButton(
          tooltip: count == 0
              ? 'Obavijesti'
              : 'Obavijesti (nepročitanih: $count)',
          onPressed: onPressed,
          icon: Badge(
            isLabelVisible: count > 0,
            label: Text(count > 99 ? '99+' : '$count'),
            child: const Icon(Icons.notifications_outlined),
          ),
        );
      },
    );
  }
}
