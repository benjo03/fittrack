import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/latest_news_section.dart';

/// Greets a trainer and tells whether the account is verified yet.
class TrainerHomeScreen extends StatefulWidget {
  const TrainerHomeScreen({
    super.key,
    required this.session,
    required this.news,
  });

  static const unchangedMessage = 'Status verifikacije nije promijenjen.';

  final SessionController session;
  final NewsService news;

  @override
  State<TrainerHomeScreen> createState() => _TrainerHomeScreenState();
}

class _TrainerHomeScreenState extends State<TrainerHomeScreen> {
  bool _isChecking = false;

  Future<void> _check() async {
    final messenger = ScaffoldMessenger.of(context);
    final before = widget.session.user?.trainerVerificationStatus;
    setState(() => _isChecking = true);
    String? message;
    try {
      await widget.session.refreshUser();
      final after = widget.session.user?.trainerVerificationStatus;
      if (after != null && after == before) {
        message = TrainerHomeScreen.unchangedMessage;
      }
    } on ApiException catch (error) {
      // An expired session has its own message.
      if (widget.session.status == SessionStatus.signedIn) {
        message = error.message;
      }
    }
    if (message != null) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(message)));
    }
    if (mounted) {
      setState(() => _isChecking = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final user = widget.session.user;
    final status = user?.trainerVerificationStatus;
    final (icon, message) = switch (status) {
      TrainerVerificationStatuses.verified => (
        Icons.verified_outlined,
        'Vaš trenerski nalog je verifikovan.',
      ),
      TrainerVerificationStatuses.rejected => (
        Icons.cancel_outlined,
        'Verifikacija trenerskog naloga je odbijena.',
      ),
      _ => (Icons.hourglass_top, 'Vaš nalog čeka verifikaciju administratora.'),
    };

    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        Text(
          'Zdravo, ${user?.firstName}!',
          style: theme.textTheme.headlineSmall,
        ),
        const SizedBox(height: 16),
        Card(
          child: ListTile(leading: Icon(icon), title: Text(message)),
        ),
        if (status == TrainerVerificationStatuses.pending) ...[
          const SizedBox(height: 16),
          DisabledWithReasonButton(
            onPressed: _check,
            disabledReason: _isChecking ? 'Provjera je u toku.' : null,
            child: const Text('Provjeri status'),
          ),
        ],
        const SizedBox(height: 24),
        LatestNewsSection(service: widget.news),
      ],
    );
  }
}
