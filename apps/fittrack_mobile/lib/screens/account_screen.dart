import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

class AccountScreen extends StatefulWidget {
  const AccountScreen({super.key, required this.session, required this.user});

  final SessionController session;
  final User user;

  @override
  State<AccountScreen> createState() => _AccountScreenState();
}

class _AccountScreenState extends State<AccountScreen> {
  bool _isLoggingOut = false;

  Future<void> _logout() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Odjava',
      message: 'Da li ste sigurni da se želite odjaviti?',
      confirmLabel: 'Odjavi se',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isLoggingOut = true);
    await widget.session.logout();
  }

  Widget _detail(IconData icon, String label, String value) =>
      ListTile(leading: Icon(icon), title: Text(value), subtitle: Text(label));

  @override
  Widget build(BuildContext context) {
    final user = widget.user;
    final bio = user.bio;

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        _detail(Icons.badge_outlined, 'Ime i prezime', user.fullName),
        _detail(Icons.person_outline, 'Korisničko ime', user.username),
        _detail(Icons.mail_outline, 'E-mail', user.email),
        _detail(
          Icons.phone_outlined,
          'Telefon',
          user.phoneNumber ?? 'Nije unesen',
        ),
        if (bio != null) _detail(Icons.notes, 'Biografija', bio),
        const SizedBox(height: 16),
        DisabledWithReasonButton(
          onPressed: _logout,
          disabledReason: _isLoggingOut ? 'Odjava je u toku.' : null,
          child: const Text('Odjava'),
        ),
      ],
    );
  }
}
