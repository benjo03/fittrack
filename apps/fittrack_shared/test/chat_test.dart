import 'dart:async';
import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

Map<String, dynamic> messageJson({
  int id = 1,
  String senderRole = 'Client',
  String content = 'Zdravo',
  String sentAt = '2026-12-21T10:00:00',
  String? readAt,
}) => {
  'id': id,
  'clientPlanId': 5,
  'senderRole': senderRole,
  'senderName': 'Amar Hadžić',
  'content': content,
  'sentAt': sentAt,
  'readAt': readAt,
};

Map<String, dynamic> conversationJson({
  int unreadCount = 2,
  bool canSend = true,
  String? lastMessage = 'Zdravo',
}) => {
  'clientPlanId': 5,
  'planName': 'Snaga 12',
  'otherPartyName': 'Amar Hadžić',
  'status': 'Confirmed',
  'canSend': canSend,
  'lastMessage': lastMessage,
  'lastMessageAt': lastMessage == null ? null : '2026-12-21T10:00:00',
  'unreadCount': unreadCount,
};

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

void main() {
  group('ChatMessage', () {
    test('reads a message, treats the time as UTC and knows its owner', () {
      final message = ChatMessage.fromJson(messageJson());

      expect(message.content, 'Zdravo');
      expect(message.sentAt.isUtc, isTrue);
      expect(message.readAt, isNull);
      expect(message.isMine(AppRoles.client), isTrue);
      expect(message.isMine(AppRoles.trainer), isFalse);
    });

    test('a response without the expected fields is rejected', () {
      expect(
        () => ChatMessage.fromJson({'id': 1}),
        throwsA(isA<ApiException>()),
      );
    });
  });

  group('Conversation', () {
    test('reads a conversation with and without a last message', () {
      final item = Conversation.fromJson(conversationJson());
      final empty = Conversation.fromJson(
        conversationJson(lastMessage: null, unreadCount: 0),
      );

      expect(item.otherPartyName, 'Amar Hadžić');
      expect(item.unreadCount, 2);
      expect(item.lastMessageAt, isNotNull);
      expect(empty.lastMessage, isNull);
      expect(empty.lastMessageAt, isNull);
    });
  });

  group('ChatService', () {
    test('lists, reads history, sends and marks read', () async {
      final calls = <String>[];
      String? sentBody;
      final client = ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          calls.add('${request.method} ${request.url.path}');
          final path = request.url.path;
          Map<String, dynamic> page(Map<String, dynamic> item) => {
            'items': [item],
            'page': 1,
            'pageSize': 30,
            'totalCount': 1,
            'totalPages': 1,
          };
          Object? body;
          if (path == '/chat/conversations') {
            body = page(conversationJson());
          } else if (path == '/chat/conversations/5') {
            body = conversationJson();
          } else if (path.endsWith('/messages') && request.method == 'GET') {
            body = page(messageJson());
          } else if (path.endsWith('/messages')) {
            sentBody = request.body;
            body = messageJson(id: 2, content: 'Odgovor');
          } else if (path == '/chat/unread-count') {
            body = {'count': 3};
          } else if (path.endsWith('/read')) {
            return http.Response('', 204);
          }
          if (body == null) {
            return http.Response('', 404);
          }
          return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
        }),
      );
      final service = ChatService(client);

      final list = await service.conversations(page: 1, pageSize: 20);
      final one = await service.conversation(5);
      final history = await service.messages(5, page: 1, pageSize: 30);
      final sent = await service.send(5, 'Odgovor');
      await service.markRead(5);
      final unread = await service.unreadCount();

      expect(list.items.single.planName, 'Snaga 12');
      expect(one.canSend, isTrue);
      expect(history.items.single.content, 'Zdravo');
      expect(sent.content, 'Odgovor');
      expect(jsonDecode(sentBody!), {'content': 'Odgovor'});
      expect(unread, 3);
      expect(calls, contains('POST /chat/conversations/5/read'));
      expect(calls, contains('GET /chat/conversations/5/messages'));
    });
  });

  group('Validators.chatMessage', () {
    test('an empty or blank message is rejected with the reason', () {
      expect(Validators.chatMessage(null), 'Poruka ne smije biti prazna.');
      expect(Validators.chatMessage('   '), 'Poruka ne smije biti prazna.');
    });

    test('the limit is 2000 characters of the trimmed text', () {
      expect(Validators.chatMessage('a' * 2000), isNull);
      expect(Validators.chatMessage('  ${'a' * 2000}  '), isNull);
      expect(
        Validators.chatMessage('a' * 2001),
        'Poruka može imati najviše 2000 znakova.',
      );
    });
  });

  group('ChatCenter', () {
    test(
      'reads the unread count and again when notifications change',
      () async {
        var unread = 1;
        final client = ApiClient(
          baseUrl: 'http://api.test',
          httpClient: MockClient((request) async {
            if (request.url.path == '/chat/unread-count') {
              return http.Response.bytes(
                utf8.encode(jsonEncode({'count': unread})),
                200,
              );
            }
            if (request.url.path == '/notifications/unread-count') {
              return http.Response.bytes(
                utf8.encode(jsonEncode({'count': 0})),
                200,
              );
            }
            return http.Response('', 404);
          }),
        );
        final notifications = NotificationCenter(
          service: NotificationService(client),
          link: FakeNotificationLink(),
        );
        final center = ChatCenter(
          service: ChatService(client),
          notifications: notifications,
        );

        await center.start();
        expect(center.unreadCount, 1);

        unread = 2;
        await notifications.refresh();
        await Future<void>.delayed(Duration.zero);
        await Future<void>.delayed(Duration.zero);

        expect(center.unreadCount, 2);
        center.dispose();
        notifications.dispose();
      },
    );
  });
}
