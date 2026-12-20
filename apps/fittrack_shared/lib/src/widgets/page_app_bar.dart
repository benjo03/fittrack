import 'package:material_ui/material_ui.dart';

/// Title bar of a page. A page opened on top of another gets Back (one step)
/// and X (close everything down to the first page).
class PageAppBar extends StatelessWidget implements PreferredSizeWidget {
  const PageAppBar({
    super.key,
    required this.title,
    this.confirmClose,
    this.blockedReason,
    this.actions = const [],
  });

  final String title;

  /// Asked before X closes the page; false keeps it open. Back goes through the
  /// route's `PopScope`, which X skips.
  final Future<bool> Function()? confirmClose;

  /// Why the page cannot be left right now. When set, Back and X are disabled
  /// and show it as their tooltip.
  final String? blockedReason;

  /// Buttons at the right edge, left of the X.
  final List<Widget> actions;

  @override
  Size get preferredSize => const Size.fromHeight(kToolbarHeight);

  @override
  Widget build(BuildContext context) {
    final navigator = Navigator.of(context);
    final isPushed = ModalRoute.of(context)?.canPop ?? false;
    final blocked = blockedReason;

    return AppBar(
      automaticallyImplyLeading: false,
      leading: isPushed
          ? IconButton(
              icon: const Icon(Icons.arrow_back),
              tooltip: blocked ?? 'Nazad',
              onPressed: blocked == null ? navigator.maybePop : null,
            )
          : null,
      title: Text(title),
      actions: [
        ...actions,
        if (isPushed)
          IconButton(
            icon: const Icon(Icons.close),
            tooltip: blocked ?? 'Zatvori',
            onPressed: blocked != null
                ? null
                : () async {
                    final confirm = confirmClose;
                    if (confirm != null && !await confirm()) {
                      return;
                    }
                    if (navigator.mounted) {
                      navigator.popUntil((route) => route.isFirst);
                    }
                  },
          ),
      ],
    );
  }
}
