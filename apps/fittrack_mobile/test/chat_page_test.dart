import 'dart:async';

import 'package:fittrack_mobile/screens/chat_page.dart';
import 'package:fittrack_mobile/screens/conversation_list_page.dart';
import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

ChatMessage message(
  int id,
  String content, {
  String senderRole = AppRoles.trainer,
  int minute = 0,
}) => ChatMessage(
  id: id,
  clientPlanId: 5,
  senderRole: senderRole,
  senderName: 'Amar Test',
  content: content,
  sentAt: DateTime.utc(2026, 12, 21, 10, minute),
);

const conversation = Conversation(
  clientPlanId: 5,
  planName: 'Snaga 12',
  otherPartyName: 'Amar Test',
  canSend: true,
  unreadCount: 0,
);

class FakeChatService extends ChatService {
  FakeChatService() : super(ApiClient(baseUrl: 'http://api.test'));

  List<ChatMessage> history = [];
  List<Conversation> conversationList = [];
  final sent = <String>[];
  final readCalls = <int>[];
  final pagesAsked = <int>[];
  int total = 0;
  ApiException? sendFailure;

  @override
  Future<PagedResult<Conversation>> conversations({
    required int page,
    required int pageSize,
  }) async => PagedResult(
    items: conversationList,
    page: 1,
    pageSize: pageSize,
    totalCount: conversationList.length,
    totalPages: 1,
  );

  @override
  Future<PagedResult<ChatMessage>> messages(
    int clientPlanId, {
    required int page,
    required int pageSize,
  }) async {
    pagesAsked.add(page);
    final start = (page - 1) * pageSize;
    final items = history.skip(start).take(pageSize).toList();
    return PagedResult(
      items: items,
      page: page,
      pageSize: pageSize,
      totalCount: total == 0 ? history.length : total,
      totalPages: 1,
    );
  }

  @override
  Future<ChatMessage> send(int clientPlanId, String content) async {
    final failure = sendFailure;
    if (failure != null) {
      throw failure;
    }
    sent.add(content);
    return message(100 + sent.length, content, senderRole: AppRoles.client);
  }

  @override
  Future<void> markRead(int clientPlanId) async => readCalls.add(clientPlanId);

  @override
  Future<int> unreadCount() async => 0;
}

class FakeChatLink implements ChatLink {
  final receivedController = StreamController<ChatMessage>.broadcast();
  final readController = StreamController<MessagesRead>.broadcast();
  final reconnectedController = StreamController<void>.broadcast();
  final joined = <int>[];
  final left = <int>[];

  @override
  Stream<ChatMessage> get received => receivedController.stream;

  @override
  Stream<void> get reconnected => reconnectedController.stream;

  @override
  Stream<MessagesRead> get read => readController.stream;

  @override
  Future<void> join(int clientPlanId) async => joined.add(clientPlanId);

  @override
  Future<void> leave(int clientPlanId) async => left.add(clientPlanId);

  @override
  Future<void> stop() async {}
}

class FakeNotificationLink implements NotificationLink {
  @override
  Stream<AppNotification> get received => const Stream.empty();

  @override
  Stream<void> get reconnected => const Stream.empty();

  @override
  Future<void> start() async {}

  @override
  Future<void> stop() async {}
}

class Harness {
  Harness({this.chat = conversation}) {
    chatCenter = ChatCenter(service: service, notifications: notifications);
  }

  final Conversation chat;
  final service = FakeChatService();
  final link = FakeChatLink();
  final notifications = NotificationCenter(
    service: _FakeNotificationService(),
    link: FakeNotificationLink(),
  );
  late final ChatCenter chatCenter;

  Future<void> open(WidgetTester tester) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.dark(),
        home: ChatPage(
          conversation: chat,
          role: AppRoles.client,
          service: service,
          link: link,
          chatCenter: chatCenter,
          notifications: notifications,
        ),
      ),
    );
    await tester.pumpAndSettle();
  }
}

class _FakeNotificationService extends NotificationService {
  _FakeNotificationService() : super(ApiClient(baseUrl: 'http://api.test'));

  @override
  Future<int> unreadCount() async => 0;
}

void main() {
  testWidgets(
    'opening shows the history, joins the conversation and reads it',
    (tester) async {
      final harness = Harness();
      harness.service.history = [message(2, 'Kako ide?'), message(1, 'Zdravo')];

      await harness.open(tester);

      expect(find.text('Kako ide?'), findsOneWidget);
      expect(find.text('Zdravo'), findsOneWidget);
      expect(find.text('Amar Test'), findsOneWidget);
      expect(
        find.text(formatTime(DateTime.utc(2026, 12, 21, 10))),
        findsWidgets,
      );
      expect(harness.link.joined, [5]);
      expect(harness.service.readCalls, [5]);
    },
  );

  testWidgets('a message that arrives live appears and is read', (
    tester,
  ) async {
    final harness = Harness();
    await harness.open(tester);
    expect(find.text('Još nema poruka. Napišite prvu poruku.'), findsOneWidget);

    harness.link.receivedController.add(message(9, 'Stiglo uživo'));
    await tester.pumpAndSettle();

    expect(find.text('Stiglo uživo'), findsOneWidget);
    expect(harness.service.readCalls.length, 2);
  });

  testWidgets('sending is disabled while empty and says why', (tester) async {
    final harness = Harness();
    await harness.open(tester);

    final button = tester.widget<IconButton>(find.byType(IconButton).last);
    expect(button.onPressed, isNull);
    expect(find.byTooltip(ChatPage.emptyInputReason), findsOneWidget);
  });

  testWidgets('a long message shows the limit under the field', (tester) async {
    final harness = Harness();
    await harness.open(tester);

    await tester.enterText(find.byType(TextFormField), 'a' * 2001);
    await tester.pump();

    expect(find.text(Validators.chatMessageTooLongMessage), findsOneWidget);
    final button = tester.widget<IconButton>(find.byType(IconButton).last);
    expect(button.onPressed, isNull);
  });

  testWidgets('sending adds the message and clears the field', (tester) async {
    final harness = Harness();
    await harness.open(tester);

    await tester.enterText(find.byType(TextFormField), '  Pozdrav treneru  ');
    await tester.pump();
    await tester.tap(find.byIcon(Icons.send));
    await tester.pumpAndSettle();

    expect(harness.service.sent, ['Pozdrav treneru']);
    expect(find.text('Pozdrav treneru'), findsOneWidget);
    expect(
      tester.widget<TextFormField>(find.byType(TextFormField)).controller!.text,
      isEmpty,
    );
  });

  testWidgets('a refused send shows the server message and keeps the text', (
    tester,
  ) async {
    final harness = Harness();
    harness.service.sendFailure = const ApiException(
      'Poruke se mogu slati samo dok je plan potvrđen.',
      statusCode: 400,
    );
    await harness.open(tester);

    await tester.enterText(find.byType(TextFormField), 'Zdravo');
    await tester.pump();
    await tester.tap(find.byIcon(Icons.send));
    await tester.pumpAndSettle();

    expect(find.text(ChatPage.cannotSendReason), findsOneWidget);
    expect(
      tester.widget<TextFormField>(find.byType(TextFormField)).controller!.text,
      'Zdravo',
    );
  });

  testWidgets(
    'a conversation that is no longer confirmed cannot be written to',
    (tester) async {
      final harness = Harness(
        chat: const Conversation(
          clientPlanId: 5,
          planName: 'Snaga 12',
          otherPartyName: 'Amar Test',
          canSend: false,
          unreadCount: 0,
        ),
      );
      harness.service.history = [message(1, 'Stara poruka')];

      await harness.open(tester);

      expect(find.text('Stara poruka'), findsOneWidget);
      expect(find.byType(TextFormField), findsNothing);
      expect(find.text(ChatPage.cannotSendReason), findsOneWidget);
    },
  );

  testWidgets('scrolling up reads the next page of older messages', (
    tester,
  ) async {
    final harness = Harness();
    harness.service.history = [
      for (var i = 60; i >= 1; i--) message(i, 'Poruka $i', minute: i % 60),
    ];
    await harness.open(tester);
    expect(harness.service.pagesAsked, [1]);

    await tester.drag(find.byType(ListView), const Offset(0, 3000));
    await tester.pumpAndSettle();

    expect(harness.service.pagesAsked, contains(2));
  });

  testWidgets('leaving the page leaves the conversation', (tester) async {
    final harness = Harness();
    await harness.open(tester);

    await tester.pumpWidget(const SizedBox());

    expect(harness.link.left, [5]);
  });

  group('read ticks', () {
    ChatMessage own(int id, DateTime local, {DateTime? readAt}) => ChatMessage(
      id: id,
      clientPlanId: 5,
      senderRole: AppRoles.client,
      senderName: 'Ja',
      content: 'Moja poruka $id',
      sentAt: local.toUtc(),
      readAt: readAt,
    );

    final base = DateTime.now().subtract(const Duration(minutes: 30));

    testWidgets('one grey tick while sent, two primary ticks once read', (
      tester,
    ) async {
      final handle = tester.ensureSemantics();
      final harness = Harness();
      harness.service.history = [
        message(3, 'Od trenera'),
        own(2, base, readAt: DateTime.now().toUtc()),
        own(1, base.subtract(const Duration(minutes: 5))),
      ];
      await harness.open(tester);

      expect(find.byIcon(Icons.done), findsOneWidget);
      expect(find.byIcon(Icons.done_all), findsOneWidget);
      expect(find.bySemanticsLabel('Poslano'), findsOneWidget);
      expect(find.bySemanticsLabel('Pročitano'), findsOneWidget);
      final scheme = AppTheme.dark().colorScheme;
      expect(
        tester.widget<Icon>(find.byIcon(Icons.done)).color,
        scheme.onSurfaceVariant,
      );
      expect(
        tester.widget<Icon>(find.byIcon(Icons.done_all)).color,
        scheme.primary,
      );
      handle.dispose();
    });

    testWidgets('the other side has no ticks on its messages', (tester) async {
      final harness = Harness();
      harness.service.history = [message(1, 'Od trenera')];
      await harness.open(tester);

      expect(find.byIcon(Icons.done), findsNothing);
      expect(find.byIcon(Icons.done_all), findsNothing);
    });

    testWidgets(
      'a MessagesRead push of the trainer turns the ticks without a reload',
      (tester) async {
        final harness = Harness();
        harness.service.history = [
          own(2, base),
          own(1, base.subtract(const Duration(minutes: 5))),
        ];
        await harness.open(tester);
        expect(find.byIcon(Icons.done), findsNWidgets(2));
        final loads = harness.service.pagesAsked.length;

        harness.link.readController.add(
          MessagesRead(
            clientPlanId: 5,
            readerRole: AppRoles.trainer,
            readAt: DateTime.now().toUtc(),
            upTo: base.toUtc(),
          ),
        );
        await tester.pumpAndSettle();

        expect(find.byIcon(Icons.done_all), findsNWidgets(2));
        expect(find.byIcon(Icons.done), findsNothing);
        expect(harness.service.pagesAsked.length, loads);
      },
    );

    testWidgets('a push that does not concern the user changes nothing', (
      tester,
    ) async {
      final harness = Harness();
      harness.service.history = [
        own(2, base),
        own(1, base.subtract(const Duration(minutes: 5))),
      ];
      await harness.open(tester);
      final now = DateTime.now().toUtc();

      harness.link.readController
        // the user's own reading, another conversation, and a message newer than the read point
        ..add(
          MessagesRead(
            clientPlanId: 5,
            readerRole: AppRoles.client,
            readAt: now,
            upTo: now,
          ),
        )
        ..add(
          MessagesRead(
            clientPlanId: 6,
            readerRole: AppRoles.trainer,
            readAt: now,
            upTo: now,
          ),
        )
        ..add(
          MessagesRead(
            clientPlanId: 5,
            readerRole: AppRoles.trainer,
            readAt: now,
            upTo: base.subtract(const Duration(minutes: 3)).toUtc(),
          ),
        );
      await tester.pumpAndSettle();

      expect(find.byIcon(Icons.done_all), findsOneWidget);
      expect(find.byIcon(Icons.done), findsOneWidget);
    });
  });

  group('day separators and times', () {
    final today = DateTime.now();
    final midnight = DateTime(today.year, today.month, today.day);

    List<String> chips(WidgetTester tester) => tester
        .widgetList<DaySeparator>(find.byType(DaySeparator))
        .map((chip) => formatDayLabel(chip.day))
        .toList();

    testWidgets(
      'Danas, Jučer and an older date, with the local midnight between',
      (tester) async {
        final harness = Harness();
        final older = midnight.subtract(const Duration(days: 10, hours: -12));
        harness.service.history = [
          message(
            3,
            'Poslije ponoći',
          ).asAt(midnight.add(const Duration(minutes: 1))),
          message(
            2,
            'Prije ponoći',
          ).asAt(midnight.subtract(const Duration(minutes: 1))),
          message(1, 'Staro').asAt(older),
        ];
        await harness.open(tester);

        expect(
          chips(tester),
          unorderedEquals(['Danas', 'Jučer', formatDate(older)]),
        );
        expect(find.text('00:01'), findsOneWidget);
        expect(find.text('23:59'), findsOneWidget);
        expect(find.text('12:00'), findsOneWidget);
      },
    );

    testWidgets(
      'the oldest loaded message gets no chip while an older page exists',
      (tester) async {
        tester.view
          ..physicalSize = const Size(800, 3000)
          ..devicePixelRatio = 1;
        addTearDown(tester.view.reset);
        final harness = Harness();
        final start = DateTime(2026, 1, 10, 8, 30);
        harness.service.history = [
          for (var i = 39; i >= 0; i--)
            message(
              i + 1,
              'Poruka ${i + 1}',
            ).asAt(start.add(Duration(hours: i))),
        ];
        await harness.open(tester);

        // The whole first page (the newest 30, from 10 January 18:30) is on screen.
        expect(find.text('Poruka 11'), findsOneWidget);
        expect(chips(tester), ['11.01.2026.']);
      },
    );
    testWidgets(
      'one chip per day, also across the seam of a loaded older page',
      (tester) async {
        tester.view
          ..physicalSize = const Size(800, 1500)
          ..devicePixelRatio = 1;
        addTearDown(tester.view.reset);
        final harness = Harness();
        final start = DateTime(2026, 1, 10, 8, 30);
        // 40 hourly messages: 10 January up to 15:30... the seam of page 1 and 2 lies inside 10 January.
        harness.service.history = [
          for (var i = 39; i >= 0; i--)
            message(
              i + 1,
              'Poruka ${i + 1}',
            ).asAt(start.add(Duration(hours: i))),
        ];
        await harness.open(tester);
        expect(harness.service.pagesAsked, [1]);
        expect(chips(tester), isNot(contains('10.01.2026.')));

        await tester.drag(find.byType(ListView), const Offset(0, 3000));
        await tester.pumpAndSettle();
        await tester.drag(find.byType(ListView), const Offset(0, 3000));
        await tester.pumpAndSettle();

        expect(harness.service.pagesAsked, contains(2));
        final labels = chips(tester);
        expect(labels.where((label) => label == '10.01.2026.'), hasLength(1));
        expect(labels.where((label) => label == '11.01.2026.'), hasLength(1));
      },
    );
  });

  group('conversation list time', () {
    testWidgets('the time today, Jučer yesterday, the date before that', (
      tester,
    ) async {
      final harness = Harness();
      final now = DateTime.now();
      final midnight = DateTime(now.year, now.month, now.day);
      Conversation at(String name, DateTime local) => Conversation(
        clientPlanId: name.length,
        planName: 'Snaga 12',
        otherPartyName: name,
        canSend: true,
        unreadCount: 0,
        lastMessage: 'Tekst',
        lastMessageAt: local.toUtc(),
      );
      harness.service.conversationList = [
        at('Danas Osoba', midnight.add(const Duration(hours: 9, minutes: 7))),
        at('Jucer Osoba', midnight.subtract(const Duration(hours: 5))),
        at('Staro Osoba', DateTime(2026, 12, 1, 9, 7)),
      ];

      await tester.pumpWidget(
        MaterialApp(
          theme: AppTheme.dark(),
          home: ConversationListPage(
            role: AppRoles.client,
            service: harness.service,
            link: harness.link,
            chatCenter: harness.chatCenter,
            notifications: harness.notifications,
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('09:07'), findsOneWidget);
      expect(find.text('Jučer'), findsOneWidget);
      expect(find.text('01.12.2026.'), findsOneWidget);
    });
  });
}

extension on ChatMessage {
  // The same message sent at a local time (the server sends UTC).
  ChatMessage asAt(DateTime local) => ChatMessage(
    id: id,
    clientPlanId: clientPlanId,
    senderRole: senderRole,
    senderName: senderName,
    content: content,
    sentAt: local.toUtc(),
  );
}
