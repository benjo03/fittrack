import 'package:material_ui/material_ui.dart';

/// Title bar of a page. A page opened on top of another gets Back (one step)
/// and X (close everything down to the first page).
class PageAppBar extends StatelessWidget implements PreferredSizeWidget {
  const PageAppBar({super.key, required this.title});

  final String title;

  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);

  @override
  Widget build(BuildContext context) {
    final navigator = Navigator.of(context);
    final isPushed = ModalRoute.of(context)?.canPop ?? false;

    return AppBar(
      automaticallyImplyLeading: false,
      leading: isPushed
          ? IconButton(
              icon: const Icon(Icons.arrow_back),
              tooltip: 'Nazad',
              onPressed: navigator.maybePop,
            )
          : null,
      title: Text(title),
      actions: [
        if (isPushed)
          IconButton(
            icon: const Icon(Icons.close),
            tooltip: 'Zatvori',
            onPressed: () => navigator.popUntil((route) => route.isFirst),
          ),
      ],
    );
  }
}
