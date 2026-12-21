import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

/// The message icon of the app bar. The dot shows while a conversation has
/// unread messages, kept live by [center].
class ChatIconButton extends StatelessWidget {
  const ChatIconButton({
    super.key,
    required this.center,
    required this.onPressed,
  });

  final ChatCenter center;
  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: center,
      builder: (context, _) {
        final hasUnread = center.unreadCount > 0;
        return IconButton(
          tooltip: hasUnread ? 'Poruke (ima nepročitanih)' : 'Poruke',
          onPressed: onPressed,
          icon: Badge(
            isLabelVisible: hasUnread,
            child: const Icon(Icons.chat_bubble_outline),
          ),
        );
      },
    );
  }
}
