import '../formatting/date_format.dart';

/// One row of the news list: the start of the text only.
class NewsListItem {
  const NewsListItem({
    required this.id,
    required this.title,
    required this.excerpt,
    required this.imageUrl,
    required this.publishedAt,
    required this.isScheduled,
  });

  factory NewsListItem.fromJson(Map<String, dynamic> json) => NewsListItem(
    id: json['id'] as int,
    title: json['title'] as String,
    excerpt: json['excerpt'] as String,
    imageUrl: json['imageUrl'] as String?,
    publishedAt: parseServerTime(json['publishedAt'] as String),
    isScheduled: json['isScheduled'] as bool,
  );

  /// Used only in calls to the API, never shown.
  final int id;
  final String title;
  final String excerpt;

  /// A path on the API that changes when the image is replaced.
  final String? imageUrl;
  final DateTime publishedAt;

  /// True while the publish time is still ahead; only an Admin receives these.
  final bool isScheduled;
}

/// A news item with its full text.
class NewsDetails {
  const NewsDetails({
    required this.id,
    required this.title,
    required this.content,
    required this.imageUrl,
    required this.publishedAt,
    required this.isScheduled,
    required this.authorName,
  });

  factory NewsDetails.fromJson(Map<String, dynamic> json) => NewsDetails(
    id: json['id'] as int,
    title: json['title'] as String,
    content: json['content'] as String,
    imageUrl: json['imageUrl'] as String?,
    publishedAt: parseServerTime(json['publishedAt'] as String),
    isScheduled: json['isScheduled'] as bool,
    authorName: json['authorName'] as String,
  );

  final int id;
  final String title;
  final String content;
  final String? imageUrl;
  final DateTime publishedAt;
  final bool isScheduled;
  final String authorName;
}
