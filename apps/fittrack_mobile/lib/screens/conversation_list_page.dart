import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import 'chat_page.dart';

/// The conversations of the signed in trainer or client, the latest first. A
/// dot marks a conversation with unread messages. The list reads again when
/// [ChatCenter.revision] changes.
class ConversationListPage extends StatefulWidget {
  const ConversationListPage({
    super.key,
    required this.role,
    required this.service,
    required this.link,
    required this.chatCenter,
    required this.notifications,
  });

  static const pageSize = 20;
  static const emptyText =
      'Nemate nijedan razgovor. Razgovor se otvara kada trener potvrdi plan.';

  final String role;
  final ChatService service;
  final ChatLink link;
  final ChatCenter chatCenter;
  final NotificationCenter notifications;

  @override
  State<ConversationListPage> createState() => _ConversationListPageState();
}

class _ConversationListPageState extends State<ConversationListPage> {
  final _items = <Conversation>[];
  int _page = 0;
  int _totalCount = 0;
  int _loadCount = 0;
  int _seenRevision = 0;
  bool _isLoading = false;
  String? _error;

  bool get _hasMore => _items.length < _totalCount;

  @override
  void initState() {
    super.initState();
    _seenRevision = widget.chatCenter.revision;
    widget.chatCenter.addListener(_onCenterChanged);
    _load(reset: true);
  }

  @override
  void dispose() {
    widget.chatCenter.removeListener(_onCenterChanged);
    super.dispose();
  }

  void _onCenterChanged() {
    if (widget.chatCenter.revision != _seenRevision) {
      _seenRevision = widget.chatCenter.revision;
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
      final result = await widget.service.conversations(
        page: page,
        pageSize: ConversationListPage.pageSize,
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

  Future<void> _open(Conversation conversation) => Navigator.of(context).push(
    MaterialPageRoute<void>(
      builder: (_) => ChatPage(
        conversation: conversation,
        role: widget.role,
        service: widget.service,
        link: widget.link,
        chatCenter: widget.chatCenter,
        notifications: widget.notifications,
      ),
    ),
  );

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Poruke'),
      body: _buildBody(Theme.of(context)),
    );
  }

  Widget _buildBody(ThemeData theme) {
    if (_items.isEmpty) {
      final error = _error;
      if (error != null) {
        return LoadErrorView(message: error, onRetry: () => _load(reset: true));
      }
      return _isLoading
          ? const Center(child: CircularProgressIndicator())
          : Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Text(
                  ConversationListPage.emptyText,
                  style: theme.textTheme.bodyMedium,
                  textAlign: TextAlign.center,
                ),
              ),
            );
    }

    return RefreshIndicator(
      onRefresh: () => _load(reset: true),
      child: ListView.separated(
        itemCount: _items.length + 1,
        separatorBuilder: (_, _) => const Divider(height: 1),
        itemBuilder: (context, index) {
          if (index == _items.length) {
            return _hasMore
                ? Padding(
                    padding: const EdgeInsets.all(12),
                    child: Center(
                      child: _isLoading
                          ? const CircularProgressIndicator()
                          : TextButton(
                              onPressed: _load,
                              child: const Text('Učitaj još'),
                            ),
                    ),
                  )
                : const SizedBox.shrink();
          }
          return _ConversationTile(
            conversation: _items[index],
            onTap: () => _open(_items[index]),
          );
        },
      ),
    );
  }
}

class _ConversationTile extends StatelessWidget {
  const _ConversationTile({required this.conversation, required this.onTap});

  final Conversation conversation;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final hasUnread = conversation.unreadCount > 0;
    final name = conversation.otherPartyName;
    final lastMessage = conversation.lastMessage;
    final lastAt = conversation.lastMessageAt;
    final titleStyle = hasUnread
        ? theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700)
        : theme.textTheme.titleMedium;

    return ListTile(
      onTap: onTap,
      leading: CircleAvatar(
        child: Text(name.isEmpty ? '?' : name.characters.first.toUpperCase()),
      ),
      title: Text(
        name,
        style: titleStyle,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
      ),
      subtitle: Text(
        lastMessage == null
            ? conversation.planName
            : '${conversation.planName}\n$lastMessage',
        maxLines: 2,
        overflow: TextOverflow.ellipsis,
      ),
      isThreeLine: lastMessage != null,
      trailing: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        crossAxisAlignment: CrossAxisAlignment.end,
        children: [
          if (lastAt != null)
            Text(formatListTime(lastAt), style: theme.textTheme.labelSmall),
          if (hasUnread)
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: Tooltip(
                message: 'Nepročitane poruke',
                child: Icon(
                  Icons.circle,
                  size: 12,
                  color: theme.colorScheme.primary,
                ),
              ),
            ),
        ],
      ),
    );
  }
}
