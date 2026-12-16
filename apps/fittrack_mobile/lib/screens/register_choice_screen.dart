import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'register_screen.dart';

class RegisterChoiceScreen extends StatelessWidget {
  const RegisterChoiceScreen({
    super.key,
    required this.session,
    required this.accounts,
  });

  final SessionController session;
  final AccountService accounts;

  void _open(BuildContext context, {required bool isTrainer}) {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (context) => RegisterScreen(
          session: session,
          accounts: accounts,
          isTrainer: isTrainer,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Registracija'),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Card(
            child: ListTile(
              leading: const Icon(Icons.person_outline),
              title: const Text('Klijent'),
              subtitle: const Text('Želim trenirati i pratiti svoj napredak.'),
              onTap: () => _open(context, isTrainer: false),
            ),
          ),
          Card(
            child: ListTile(
              leading: const Icon(Icons.fitness_center),
              title: const Text('Trener'),
              subtitle: const Text('Želim prodavati planove treninga.'),
              onTap: () => _open(context, isTrainer: true),
            ),
          ),
        ],
      ),
    );
  }
}
