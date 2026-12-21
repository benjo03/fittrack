import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';

/// The chat of one plan. Messages are plain text, newest at the bottom. Older
/// ones are read when the list is scrolled up, and the position stays. New
/// ones arrive through [ChatLink].
class ChatPage extends StatefulWidget {
  const ChatPage({
    super.key,
    required this.conversation,
    required this.role,
    required this.service,
    required this.link,
    required this.chatCenter,
    required this.notifications,
  });

  static const pageSize = 30;
  static const loadOlderDistance = 200.0;
  static const emptyText = 'Još nema poruka. Napišite prvu poruku.';
  static const emptyHistoryText = 'Nema poruka u ovom razgovoru.';
  static const cannotSendReason =
      'Poruke se mogu slati samo dok je plan potvrđen.';
  static const emptyInputReason = 'Unesite poruku da biste je poslali.';

  final Conversation conversation;
  final String role;
  final ChatService service;
  final ChatLink link;
  final ChatCenter chatCenter;
  final NotificationCenter notifications;

  @override
  State<ChatPage> createState() => _ChatPageState();
}

class _ChatPageState extends State<ChatPage> {
  final _messages = <ChatMessage>[];
  final _controller = TextEditingController();
  final _scroll = ScrollController();
  final _formKey = GlobalKey<FormState>();
  final _subscriptions = <StreamSubscription<void>>[];
  int _page = 0;
  int _totalCount = 0;
  bool _isLoading = true;
  bool _isLoadingOlder = false;
  bool _isSending = false;
  String? _error;

  int get _id => widget.conversation.clientPlanId;

  bool get _hasMore => _messages.length < _totalCount;

  @override
  void initState() {
    super.initState();
    _scroll.addListener(_onScroll);
    _subscriptions
      ..add(widget.link.received.listen(_onReceived))
      ..add(widget.link.read.listen(_onRead))
      ..add(widget.link.reconnected.listen((_) => _loadFirstPage()));
    unawaited(widget.link.join(_id));
    unawaited(_loadFirstPage());
  }

  @override
  void dispose() {
    for (final subscription in _subscriptions) {
      unawaited(subscription.cancel());
    }
    unawaited(widget.link.leave(_id));
    _controller.dispose();
    _scroll.dispose();
    super.dispose();
  }

  Future<void> _loadFirstPage() async {
    try {
      final result = await widget.service.messages(
        _id,
        page: 1,
        pageSize: ChatPage.pageSize,
      );
      if (!mounted) {
        return;
      }
      setState(() {
        // A message that arrived live while the page was loading stays.
        final known = {for (final message in result.items) message.id};
        final extra = _messages.where((message) => !known.contains(message.id));
        final merged = [...extra, ...result.items]
          ..sort((a, b) => b.sentAt.compareTo(a.sentAt));
        _messages
          ..clear()
          ..addAll(merged);
        _page = 1;
        _totalCount = result.totalCount;
        _error = null;
        _isLoading = false;
      });
      unawaited(_markRead());
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
          _isLoading = false;
        });
      }
    }
  }

  Future<void> _loadOlder() async {
    if (_isLoadingOlder || !_hasMore) {
      return;
    }
    setState(() => _isLoadingOlder = true);
    try {
      final result = await widget.service.messages(
        _id,
        page: _page + 1,
        pageSize: ChatPage.pageSize,
      );
      if (!mounted) {
        return;
      }
      setState(() {
        final known = {for (final message in _messages) message.id};
        _messages.addAll(
          result.items.where((message) => !known.contains(message.id)),
        );
        _page++;
        _totalCount = result.totalCount;
      });
    } on ApiException catch (error) {
      _show(error.message);
    } finally {
      if (mounted) {
        setState(() => _isLoadingOlder = false);
      }
    }
  }

  void _onScroll() {
    if (_scroll.hasClients &&
        _scroll.position.pixels >=
            _scroll.position.maxScrollExtent - ChatPage.loadOlderDistance) {
      unawaited(_loadOlder());
    }
  }

  // The other side read the conversation: the user's own messages up to that
  // point get their second tick without a reload.
  void _onRead(MessagesRead event) {
    if (event.clientPlanId != _id || event.readerRole == widget.role) {
      return;
    }
    setState(() {
      for (var i = 0; i < _messages.length; i++) {
        final message = _messages[i];
        if (message.isMine(widget.role) &&
            message.readAt == null &&
            !message.sentAt.isAfter(event.upTo)) {
          _messages[i] = message.asRead(event.readAt);
        }
      }
    });
  }

  void _onReceived(ChatMessage message) {
    if (message.clientPlanId != _id ||
        _messages.any((item) => item.id == message.id)) {
      return;
    }
    setState(() => _messages.insert(0, message));
    if (!message.isMine(widget.role)) {
      unawaited(_markRead());
    }
  }

  // Opening the chat reads it: the server also reads this conversation's
  // notification, so both counts are read again.
  Future<void> _markRead() async {
    try {
      await widget.service.markRead(_id);
      await Future.wait([
        widget.chatCenter.refresh(),
        widget.notifications.refresh(),
      ]);
    } on ApiException catch (error) {
      debugPrint('Marking the conversation as read failed: ${error.message}');
    }
  }

  Future<void> _send() async {
    if (_isSending || !(_formKey.currentState?.validate() ?? false)) {
      return;
    }
    setState(() => _isSending = true);
    try {
      final message = await widget.service.send(_id, _controller.text.trim());
      if (!mounted) {
        return;
      }
      setState(() {
        if (!_messages.any((item) => item.id == message.id)) {
          _messages.insert(0, message);
        }
        _controller.clear();
      });
      _formKey.currentState?.reset();
      if (_scroll.hasClients) {
        unawaited(
          _scroll.animateTo(
            0,
            duration: const Duration(milliseconds: 200),
            curve: Curves.easeOut,
          ),
        );
      }
    } on ApiException catch (error) {
      _show(error.message);
    } finally {
      if (mounted) {
        setState(() => _isSending = false);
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
    final theme = Theme.of(context);
    return Scaffold(
      appBar: PageAppBar(title: widget.conversation.otherPartyName),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
            child: Align(
              alignment: Alignment.centerLeft,
              child: Text(
                widget.conversation.planName,
                style: theme.textTheme.labelMedium,
              ),
            ),
          ),
          const Divider(height: 1),
          Expanded(child: _buildMessages(theme)),
          _buildComposer(theme),
        ],
      ),
    );
  }

  Widget _buildMessages(ThemeData theme) {
    if (_isLoading) {
      return const Center(child: CircularProgressIndicator());
    }
    final error = _error;
    if (error != null && _messages.isEmpty) {
      return LoadErrorView(
        message: error,
        onRetry: () {
          setState(() {
            _isLoading = true;
            _error = null;
          });
          unawaited(_loadFirstPage());
        },
      );
    }
    if (_messages.isEmpty) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Text(
            widget.conversation.canSend
                ? ChatPage.emptyText
                : ChatPage.emptyHistoryText,
            style: theme.textTheme.bodyMedium,
            textAlign: TextAlign.center,
          ),
        ),
      );
    }

    // The list is reversed, so index 0 is the newest message at the bottom and
    // older messages are added at the far end without moving what is on screen.
    return ListView.builder(
      controller: _scroll,
      reverse: true,
      padding: const EdgeInsets.all(12),
      itemCount: _messages.length + (_isLoadingOlder ? 1 : 0),
      itemBuilder: (context, index) {
        if (index == _messages.length) {
          return const Padding(
            padding: EdgeInsets.all(8),
            child: Center(child: CircularProgressIndicator()),
          );
        }
        final message = _messages[index];
        final older = index + 1 < _messages.length
            ? _messages[index + 1]
            : null;
        // A chip above the first message of each day. The oldest loaded
        // message only gets one when no older page exists, otherwise its day
        // may continue on the next page.
        final startsDay = older == null
            ? !_hasMore
            : !isSameLocalDay(older.sentAt, message.sentAt);
        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (startsDay) DaySeparator(day: message.sentAt),
            _Bubble(message: message, isMine: message.isMine(widget.role)),
          ],
        );
      },
    );
  }

  Widget _buildComposer(ThemeData theme) {
    if (!widget.conversation.canSend) {
      return SafeArea(
        child: Container(
          width: double.infinity,
          padding: const EdgeInsets.all(16),
          color: theme.colorScheme.surfaceContainer,
          child: Text(
            ChatPage.cannotSendReason,
            style: theme.textTheme.bodyMedium,
          ),
        ),
      );
    }

    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(12, 8, 12, 8),
        child: Form(
          key: _formKey,
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: TextFormField(
                  controller: _controller,
                  minLines: 1,
                  maxLines: 4,
                  keyboardType: TextInputType.multiline,
                  textCapitalization: TextCapitalization.sentences,
                  autovalidateMode: AutovalidateMode.onUserInteraction,
                  validator: Validators.chatMessage,
                  decoration: const InputDecoration(
                    hintText: 'Napišite poruku',
                    helperText:
                        'Najviše ${Validators.chatMessageMaxLength} znakova.',
                  ),
                ),
              ),
              const SizedBox(width: 8),
              ValueListenableBuilder<TextEditingValue>(
                valueListenable: _controller,
                builder: (context, value, _) {
                  final reason = _isSending
                      ? 'Slanje je u toku.'
                      : value.text.trim().isEmpty
                      ? ChatPage.emptyInputReason
                      : Validators.chatMessage(value.text);
                  return Tooltip(
                    message: reason ?? 'Pošalji',
                    child: IconButton.filled(
                      onPressed: reason == null ? _send : null,
                      icon: const Icon(Icons.send),
                    ),
                  );
                },
              ),
            ],
          ),
        ),
      ),
    );
  }
}

/// The centred chip between messages of different days: `Danas`, `Jučer`, or
/// the date. The day is the device's local day.
class DaySeparator extends StatelessWidget {
  const DaySeparator({super.key, required this.day});

  /// Any server time of the day.
  final DateTime day;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: Container(
        margin: const EdgeInsets.symmetric(vertical: 8),
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 4),
        decoration: BoxDecoration(
          color: theme.colorScheme.surfaceContainerHigh,
          borderRadius: BorderRadius.circular(12),
        ),
        child: Text(
          formatDayLabel(day),
          style: theme.textTheme.labelSmall?.copyWith(
            color: theme.colorScheme.onSurfaceVariant,
          ),
        ),
      ),
    );
  }
}

/// One tick while a message is sent, two in the primary colour once it is
/// read. Only the user's own messages have them.
class MessageTicks extends StatelessWidget {
  const MessageTicks({super.key, required this.isRead});

  static const sentLabel = 'Poslano';
  static const readLabel = 'Pročitano';

  final bool isRead;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Semantics(
      container: true,
      label: isRead ? readLabel : sentLabel,
      child: ExcludeSemantics(
        child: Icon(
          isRead ? Icons.done_all : Icons.done,
          size: 16,
          color: isRead ? scheme.primary : scheme.onSurfaceVariant,
        ),
      ),
    );
  }
}

class _Bubble extends StatelessWidget {
  const _Bubble({required this.message, required this.isMine});

  final ChatMessage message;
  final bool isMine;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    final background = isMine
        ? scheme.primaryContainer
        : scheme.surfaceContainerHighest;
    final foreground = isMine ? scheme.onPrimaryContainer : scheme.onSurface;

    return Align(
      alignment: isMine ? Alignment.centerRight : Alignment.centerLeft,
      child: ConstrainedBox(
        constraints: BoxConstraints(
          maxWidth: MediaQuery.sizeOf(context).width * 0.8,
        ),
        child: Container(
          margin: const EdgeInsets.symmetric(vertical: 4),
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: BoxDecoration(
            color: background,
            borderRadius: BorderRadius.circular(16),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SelectableText(
                message.content,
                style: theme.textTheme.bodyMedium?.copyWith(color: foreground),
              ),
              const SizedBox(height: 4),
              Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    formatTime(message.sentAt),
                    style: theme.textTheme.labelSmall?.copyWith(
                      color: foreground,
                    ),
                  ),
                  if (isMine) ...[
                    const SizedBox(width: 4),
                    MessageTicks(isRead: message.readAt != null),
                  ],
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
