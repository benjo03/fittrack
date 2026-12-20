import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

Map<String, dynamic> notificationJson({
  int id = 1,
  bool isRead = false,
  String type = 'PlanConfirmed',
  String createdAt = '2026-12-20T08:05:00Z',
  int? targetId,
}) => {
  'id': id,
  'type': type,
  'title': 'Plan je potvrđen',
  'body': 'Trener je potvrdio plan.',
  'isRead': isRead,
  'createdAt': createdAt,
  'readAt': null,
  'targetId': targetId,
};

class FakeLink implements NotificationLink {
  final receivedController = StreamController<AppNotification>.broadcast();
  final reconnectedController = StreamController<void>.broadcast();
  int starts = 0;
  int stops = 0;

  @override
  Stream<AppNotification> get received => receivedController.stream;

  @override
  Stream<void> get reconnected => reconnectedController.stream;

  @override
  Future<void> start() async => starts++;

  @override
  Future<void> stop() async => stops++;
}

class Server {
  Server({this.unread = 0});

  int unread;
  final calls = <String>[];
  List<Map<String, dynamic>> items = [];

  late final client = ApiClient(
    baseUrl: 'http://api.test',
    httpClient: MockClient((request) async {
      calls.add('${request.method} ${request.url.path}');
      final path = request.url.path;
      if (path == '/notifications/unread-count') {
        return _json({'count': unread});
      }
      if (path == '/notifications' && request.method == 'GET') {
        return _json({
          'items': items,
          'page': 1,
          'pageSize': 20,
          'totalCount': items.length,
          'totalPages': 1,
        });
      }
      if (path.endsWith('/read') || path.endsWith('/read-all')) {
        unread = path.endsWith('/read-all') ? 0 : unread - 1;
        return http.Response('', 204);
      }
      return http.Response('', 404);
    }),
  );

  http.Response _json(Object body) =>
      http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
}

void main() {
  group('NotificationTypes', () {
    test('the names equal the ones of the server enum', () {
      final source = File(
        '../../src/FitTrack.Api/Entities/Enums/NotificationType.cs',
      ).readAsStringSync();

      for (final type in NotificationTypes.all) {
        expect(source, contains(type));
      }
    });
  });

  group('AppNotification', () {
    test('reads a notification and treats the time as UTC', () {
      final item = AppNotification.fromJson(
        notificationJson(createdAt: '2026-12-20T08:05:00'),
      );

      expect(item.title, 'Plan je potvrđen');
      expect(item.isRead, isFalse);
      expect(item.createdAt.isUtc, isTrue);
      expect(item.createdAt.hour, 8);
      expect(item.readAt, isNull);
    });

    test('reads the target id and keeps it when marked as read', () {
      final item = AppNotification.fromJson(notificationJson(targetId: 42));

      expect(item.targetId, 42);
      expect(item.asRead().targetId, 42);
      expect(AppNotification.fromJson(notificationJson()).targetId, isNull);
    });

    test('a response without the expected fields is rejected', () {
      expect(
        () => AppNotification.fromJson({'id': 1}),
        throwsA(isA<ApiException>()),
      );
    });

    test('asRead keeps the rest and sets the read time', () {
      final read = AppNotification.fromJson(notificationJson()).asRead();

      expect(read.isRead, isTrue);
      expect(read.readAt, isNotNull);
      expect(read.body, 'Trener je potvrdio plan.');
    });
  });

  group('NotificationService', () {
    test('lists a page, counts and marks as read', () async {
      final server = Server(unread: 2)..items = [notificationJson()];
      final service = NotificationService(server.client);

      final page = await service.list(page: 1, pageSize: 20);
      final count = await service.unreadCount();
      await service.markRead(5);
      await service.markAllRead();

      expect(page.items.single.id, 1);
      expect(count, 2);
      expect(server.calls, contains('POST /notifications/5/read'));
      expect(server.calls, contains('POST /notifications/read-all'));
    });
  });

  group('NotificationCenter', () {
    late Server server;
    late FakeLink link;
    late NotificationCenter center;

    setUp(() {
      server = Server(unread: 3);
      link = FakeLink();
      center = NotificationCenter(
        service: NotificationService(server.client),
        link: link,
      );
    });

    tearDown(() => center.dispose());

    test('start connects and reads the unread count', () async {
      await center.start();

      expect(link.starts, 1);
      expect(center.unreadCount, 3);
    });

    test('starting twice connects once', () async {
      await center.start();
      await center.start();

      expect(link.starts, 1);
    });

    test(
      'a pushed unread notification raises the badge and the revision',
      () async {
        await center.start();
        final revision = center.revision;

        link.receivedController.add(
          AppNotification.fromJson(notificationJson()),
        );
        await Future<void>.delayed(Duration.zero);

        expect(center.unreadCount, 4);
        expect(center.revision, greaterThan(revision));
      },
    );

    test(
      'a reconnect reads the count and tells the list to read again',
      () async {
        await center.start();
        server.unread = 7;
        final revision = center.revision;

        link.reconnectedController.add(null);
        await Future<void>.delayed(Duration.zero);
        await Future<void>.delayed(Duration.zero);

        expect(center.unreadCount, 7);
        expect(center.revision, greaterThan(revision));
      },
    );

    test('marking one as read takes the new count from the server', () async {
      await center.start();

      await center.markRead(AppNotification.fromJson(notificationJson()));

      expect(center.unreadCount, 2);
    });

    test('an already read notification is not sent again', () async {
      await center.start();

      await center.markRead(
        AppNotification.fromJson(notificationJson(isRead: true)),
      );

      expect(server.calls.where((call) => call.endsWith('/read')), isEmpty);
    });

    test('mark all read sets the count to zero', () async {
      await center.start();

      await center.markAllRead();

      expect(center.unreadCount, 0);
    });

    test('stop disconnects and ignores later pushes', () async {
      await center.start();
      await center.stop();

      link.receivedController.add(AppNotification.fromJson(notificationJson()));
      await Future<void>.delayed(Duration.zero);

      expect(link.stops, 1);
      expect(center.unreadCount, 3);
    });
  });

  group('widgets', () {
    late Server server;
    late FakeLink link;
    late NotificationCenter center;

    setUp(() {
      server = Server(unread: 2)
        ..items = [
          notificationJson(),
          notificationJson(id: 2, isRead: true, type: 'PaymentRefunded'),
        ];
      link = FakeLink();
      center = NotificationCenter(
        service: NotificationService(server.client),
        link: link,
      );
    });

    tearDown(() => center.dispose());

    testWidgets('the bell shows the unread count and updates live', (
      tester,
    ) async {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationBell(center: center, onPressed: () {}),
          ),
        ),
      );
      await center.start();
      await tester.pump();
      expect(find.text('2'), findsOneWidget);

      link.receivedController.add(AppNotification.fromJson(notificationJson()));
      await tester.pump();
      await tester.pump();

      expect(find.text('3'), findsOneWidget);
    });

    testWidgets('the bell hides the badge when everything is read', (
      tester,
    ) async {
      server.unread = 0;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationBell(center: center, onPressed: () {}),
          ),
        ),
      );
      await center.start();
      await tester.pump();

      expect(find.text('0'), findsNothing);
      expect(find.byTooltip('Obavijesti'), findsOneWidget);
    });

    testWidgets('the list shows the notifications and marks one as read', (
      tester,
    ) async {
      await center.start();
      await tester.pumpWidget(
        MaterialApp(home: NotificationsPage(center: center)),
      );
      await tester.pumpAndSettle();

      expect(find.text('Plan je potvrđen'), findsNWidgets(2));
      expect(find.textContaining('20.12.2026.'), findsNWidgets(2));

      await tester.tap(find.byType(ListTile).first);
      await tester.pumpAndSettle();

      expect(server.calls, contains('POST /notifications/1/read'));
      expect(center.unreadCount, 1);
    });

    testWidgets('a tap marks the notification as read before it is opened', (
      tester,
    ) async {
      server.items = [notificationJson(targetId: 5)];
      final opened = <String>[];
      await center.start();
      await tester.pumpWidget(
        MaterialApp(
          home: NotificationsPage(
            center: center,
            onOpen: (context, notification) async {
              opened.add('${notification.targetId} after ${server.calls.last}');
            },
          ),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.byType(ListTile).first);
      await tester.pumpAndSettle();

      expect(opened, ['5 after GET /notifications/unread-count']);
      expect(server.calls, contains('POST /notifications/1/read'));
    });

    testWidgets('a read notification opens without another read call', (
      tester,
    ) async {
      server.items = [notificationJson(isRead: true, targetId: 5)];
      var opened = 0;
      await center.start();
      await tester.pumpWidget(
        MaterialApp(
          home: NotificationsPage(
            center: center,
            onOpen: (context, notification) async => opened++,
          ),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.byType(ListTile).first);
      await tester.pumpAndSettle();

      expect(opened, 1);
      expect(server.calls.where((c) => c.endsWith('/read')), isEmpty);
    });

    testWidgets('mark all is disabled with the reason when nothing is unread', (
      tester,
    ) async {
      server.unread = 0;
      await center.start();
      await tester.pumpWidget(
        MaterialApp(home: NotificationsPage(center: center)),
      );
      await tester.pumpAndSettle();

      final button = tester.widget<TextButton>(find.byType(TextButton).first);
      expect(button.onPressed, isNull);
      expect(find.byTooltip(NotificationsPage.noUnreadReason), findsOneWidget);
    });

    testWidgets('the list reads again after a reconnect', (tester) async {
      await center.start();
      await tester.pumpWidget(
        MaterialApp(home: NotificationsPage(center: center)),
      );
      await tester.pumpAndSettle();
      final before = server.calls
          .where((c) => c == 'GET /notifications')
          .length;

      server.items = [notificationJson(id: 9)];
      link.reconnectedController.add(null);
      await tester.pumpAndSettle();

      expect(
        server.calls.where((c) => c == 'GET /notifications').length,
        greaterThan(before),
      );
      expect(find.text('Plan je potvrđen'), findsOneWidget);
    });

    testWidgets('an empty list says so', (tester) async {
      server.items = [];
      await center.start();
      await tester.pumpWidget(
        MaterialApp(home: NotificationsPage(center: center)),
      );
      await tester.pumpAndSettle();

      expect(find.text(NotificationsPage.emptyText), findsOneWidget);
    });
  });
}
