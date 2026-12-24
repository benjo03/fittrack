import 'package:material_ui/material_ui.dart';

import '../api/api_exception.dart';
import '../formatting/date_format.dart';
import '../notifications/app_notification.dart';
import '../notifications/notification_center.dart';
import 'page_app_bar.dart';

/// The notifications of the signed in user, newest first. Tapping one marks it
/// as read and then opens what it is about through [onOpen]. The list reads
/// again when [NotificationCenter.revision] changes.
class NotificationsPage extends StatefulWidget {
  const NotificationsPage({super.key, required this.center, this.onOpen});

  static const pageSize = 20;
  static const emptyText = 'Nemate nijednu obavijest.';
  static const noUnreadReason = 'Nema nepročitanih obavijesti.';
  static const allReadMessage = 'Sve obavijesti su označene kao pročitane.';

  final NotificationCenter center;

  /// Shows the item a notification is about. Called after it was marked as
  /// read, with this page's context, so a message appears on this page.
  final Future<void> Function(
    BuildContext context,
    AppNotification notification,
  )?
  onOpen;

  @override
  State<NotificationsPage> createState() => _NotificationsPageState();
}

class _NotificationsPageState extends State<NotificationsPage> {
  final _items = <AppNotification>[];
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  int _seenRevision = 0;
  bool _isLoading = false;
  bool _isMarkingAll = false;
  String? _error;

  bool get _hasMore => _items.length < _totalCount;

  @override
  void initState() {
    super.initState();
    _seenRevision = widget.center.revision;
    widget.center.addListener(_onCenterChanged);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.center.removeListener(_onCenterChanged);
    super.dispose();
  }

  void _onCenterChanged() {
    if (widget.center.revision != _seenRevision) {
      _seenRevision = widget.center.revision;
      _load(reset: true);
    }
  }

  Future<void> _load({bool reset = false}) async {
    final loadId = ++_loadCount;
    final page = reset ? 1 : _page + 1;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final result = await widget.center.service.list(
        page: page,
        pageSize: NotificationsPage.pageSize,
      );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() {
        if (reset) {
          _items.clear();
        }
        _items.addAll(result.items);
        _page = page;
        _totalCount = result.totalCount;
      });
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted && loadId == _loadCount) {
        setState(() => _isLoading = false);
      }
    }
  }

  Future<void> _open(int index) async {
    final item = _items[index];
    if (!item.isRead) {
      try {
        await widget.center.markRead(item);
        if (mounted) {
          setState(() => _items[index] = item.asRead());
        }
      } on ApiException catch (error) {
        _show(error.message);
      }
    }
    final onOpen = widget.onOpen;
    if (onOpen != null && mounted) {
      await onOpen(context, item);
    }
  }

  Future<void> _markAll() async {
    setState(() => _isMarkingAll = true);
    try {
      await widget.center.markAllRead();
      if (!mounted) {
        return;
      }
      setState(() {
        for (var i = 0; i < _items.length; i++) {
          _items[i] = _items[i].asRead();
        }
      });
      _show(NotificationsPage.allReadMessage);
    } on ApiException catch (error) {
      _show(error.message);
    } finally {
      if (mounted) {
        setState(() => _isMarkingAll = false);
      }
    }
  }

  void _show(String message) {
    if (!mounted) {
      return;
    }
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: widget.center,
      builder: (context, _) {
        final hasUnread = widget.center.unreadCount > 0;
        final reason = _isMarkingAll
            ? 'Označavanje je u toku.'
            : hasUnread
            ? null
            : NotificationsPage.noUnreadReason;
        return Scaffold(
          appBar: PageAppBar(
            title: 'Obavijesti',
            actions: [
              Tooltip(
                message: reason ?? '',
                child: TextButton(
                  onPressed: reason == null ? _markAll : null,
                  child: const Text('Označi sve'),
                ),
              ),
            ],
          ),
          body: _buildBody(Theme.of(context)),
        );
      },
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return _Message(
          text: error,
          isError: true,
          action: OutlinedButton(
            onPressed: () => _load(reset: true),
            child: const Text('Pokušaj ponovo'),
          ),
        );
      }
      return _isLoading
          ? const Center(child: CircularProgressIndicator())
          : const _Message(text: NotificationsPage.emptyText);
    }

    return ListView.separated(
      itemCount: _items.length + 1,
      separatorBuilder: (_, _) => const Divider(height: 1),
      itemBuilder: (context, index) => index == _items.length
          ? _footer()
          : _NotificationTile(
              notification: _items[index],
              onTap: () => _open(index),
            ),
    );
  }

  Widget _footer() {
    if (_isLoading) {
      return const Padding(
        padding: EdgeInsets.all(16),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    if (_error != null) {
      return TextButton(onPressed: _load, child: const Text('Pokušaj ponovo'));
    }
    return _hasMore
        ? TextButton(onPressed: _load, child: const Text('Učitaj još'))
        : const SizedBox(height: 16);
  }
}

class _NotificationTile extends StatelessWidget {
  const _NotificationTile({required this.notification, required this.onTap});

  final AppNotification notification;
  final VoidCallback onTap;

  static IconData iconFor(String type) => switch (type) {
    NotificationTypes.planPurchased => Icons.shopping_cart_outlined,
    NotificationTypes.paymentCompleted => Icons.payments_outlined,
    NotificationTypes.planConfirmed => Icons.check_circle_outline,
    NotificationTypes.planRejected => Icons.block_outlined,
    NotificationTypes.planCancelled => Icons.cancel_outlined,
    NotificationTypes.paymentRefunded => Icons.currency_exchange_outlined,
    NotificationTypes.trainerVerificationResult => Icons.verified_outlined,
    NotificationTypes.trainerAwaitsVerification => Icons.person_search_outlined,
    NotificationTypes.newMessage => Icons.chat_bubble_outline,
    NotificationTypes.personalRecord => Icons.emoji_events_outlined,
    _ => Icons.notifications_outlined,
  };

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final unread = !notification.isRead;

    return ListTile(
      tileColor: unread ? theme.colorScheme.primaryContainer : null,
      leading: Icon(
        iconFor(notification.type),
        color: unread ? theme.colorScheme.onPrimaryContainer : null,
      ),
      title: Text(
        notification.title,
        style: unread
            ? theme.textTheme.titleSmall?.copyWith(
                color: theme.colorScheme.onPrimaryContainer,
              )
            : theme.textTheme.titleSmall,
      ),
      subtitle: Text(
        '${notification.body}\n${formatDateTime(notification.createdAt)}',
      ),
      isThreeLine: true,
      trailing: unread
          ? Tooltip(
              message: 'Nepročitano. Dodirnite da otvorite i označite kao pročitano.',
              child: Icon(
                Icons.circle,
                size: 12,
                color: theme.colorScheme.primary,
              ),
            )
          : null,
      onTap: onTap,
    );
  }
}

class _Message extends StatelessWidget {
  const _Message({required this.text, this.isError = false, this.action});

  final String text;
  final bool isError;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              text,
              textAlign: TextAlign.center,
              style: isError
                  ? theme.textTheme.bodyMedium?.copyWith(
                      color: theme.colorScheme.error,
                    )
                  : theme.textTheme.bodyLarge,
            ),
            if (action != null) ...[const SizedBox(height: 12), action!],
          ],
        ),
      ),
    );
  }
}
