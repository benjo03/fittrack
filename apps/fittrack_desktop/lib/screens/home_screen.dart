import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final textTheme = Theme.of(context).textTheme;

    return Scaffold(
      appBar: const PageAppBar(title: 'Početna'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('Administracija', style: textTheme.headlineMedium),
            const SizedBox(height: 8),
            Text(
              'Prijavljeni ste na FitTrack desktop aplikaciju.',
              style: textTheme.bodyLarge,
            ),
          ],
        ),
      ),
    );
  }
}
