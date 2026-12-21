import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/latest_news_section.dart';

class ClientHomeScreen extends StatelessWidget {
  const ClientHomeScreen({super.key, required this.user, required this.news});

  final User user;
  final NewsService news;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        Text(
          'Zdravo, ${user.firstName}!',
          style: theme.textTheme.headlineSmall,
        ),
        const SizedBox(height: 8),
        const Text('Prijavljeni ste kao klijent.'),
        const SizedBox(height: 24),
        LatestNewsSection(service: news),
      ],
    );
  }
}
