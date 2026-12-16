import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

class ClientHomeScreen extends StatelessWidget {
  const ClientHomeScreen({super.key, required this.user});

  final User user;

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
      ],
    );
  }
}
