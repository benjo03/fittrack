import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/news_card.dart';

/// One news item with its full text. Read from the server, because the list
/// carries only the start of the text.
class NewsDetailsPage extends StatefulWidget {
  const NewsDetailsPage({
    super.key,
    required this.service,
    required this.id,
    required this.title,
  });

  final NewsService service;
  final int id;

  /// Shown in the bar while the item is loading.
  final String title;

  @override
  State<NewsDetailsPage> createState() => _NewsDetailsPageState();
}

class _NewsDetailsPageState extends State<NewsDetailsPage> {
  NewsDetails? _news;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final news = await widget.service.details(widget.id);
      if (mounted) {
        setState(() => _news = news);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final news = _news;
    final error = _error;

    return Scaffold(
      appBar: PageAppBar(title: widget.title),
      body: news != null
          ? _buildContent(Theme.of(context), news)
          : error != null
          ? LoadErrorView(message: error, onRetry: _load)
          : const Center(child: CircularProgressIndicator()),
    );
  }

  Widget _buildContent(ThemeData theme, NewsDetails news) => ListView(
    padding: const EdgeInsets.all(16),
    children: [
      if (news.imageUrl != null)
        LayoutBuilder(
          builder: (context, constraints) => NewsImage(
            service: widget.service,
            imageUrl: news.imageUrl,
            width: constraints.maxWidth,
            height: constraints.maxWidth / NewsCard.imageAspectRatio,
          ),
        ),
      if (news.imageUrl != null) const SizedBox(height: 16),
      Text(news.title, style: theme.textTheme.headlineSmall),
      const SizedBox(height: 4),
      Text(
        '${formatDateTime(news.publishedAt)} · ${news.authorName}',
        style: theme.textTheme.labelMedium?.copyWith(
          color: theme.colorScheme.onSurfaceVariant,
        ),
      ),
      const SizedBox(height: 16),
      Text(news.content, style: theme.textTheme.bodyLarge),
    ],
  );
}
