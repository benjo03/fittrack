import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'account_screen.dart';
import 'client_home_screen.dart';
import 'trainer_home_screen.dart';

/// The bottom navigation of a signed in trainer or client.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key, required this.session});

  final SessionController session;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  static const _titles = ['Početna', 'Nalog'];

  int _index = 0;

  @override
  Widget build(BuildContext context) {
    final user = widget.session.user;
    // Signing out clears the user just before this page is replaced.
    if (user == null) {
      return const SizedBox.shrink();
    }

    return Scaffold(
      appBar: PageAppBar(title: _titles[_index]),
      body: switch ((_index, user.role)) {
        (0, AppRoles.trainer) => TrainerHomeScreen(session: widget.session),
        (0, _) => ClientHomeScreen(user: user),
        _ => AccountScreen(session: widget.session, user: user),
      },
      bottomNavigationBar: NavigationBar(
        selectedIndex: _index,
        onDestinationSelected: (index) => setState(() => _index = index),
        destinations: [
          NavigationDestination(
            icon: const Icon(Icons.home_outlined),
            selectedIcon: const Icon(Icons.home),
            label: _titles[0],
          ),
          NavigationDestination(
            icon: const Icon(Icons.person_outline),
            selectedIcon: const Icon(Icons.person),
            label: _titles[1],
          ),
        ],
      ),
    );
  }
}
