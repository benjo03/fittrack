import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../widgets/load_error_view.dart';
import '../widgets/review_dialog.dart';

/// One purchase with its status history and the actions the signed in user may
/// take. A trainer accepts, rejects, cancels or completes; a client cancels,
/// completes or, once it is completed, rates the trainer.
class ClientPlanDetailsPage extends StatefulWidget {
  const ClientPlanDetailsPage({
    super.key,
    required this.service,
    required this.id,
    required this.title,
    required this.isTrainer,
  });

  final ClientPlanService service;

  /// Used only in calls to the API, never shown.
  final int id;
  final String title;
  final bool isTrainer;

  @override
  State<ClientPlanDetailsPage> createState() => _ClientPlanDetailsPageState();
}

class _ClientPlanDetailsPageState extends State<ClientPlanDetailsPage> {
  ClientPlanDetails? _details;
  String? _error;
  bool _isBusy = false;

  static const _busyReason = 'Promjena je u toku.';

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      final details = await widget.service.details(widget.id);
      if (mounted) {
        setState(() => _details = details);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    }
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  /// Runs a call that changes the status and shows [success]. A refused change
  /// shows the server's message and reads the purchase again, because another
  /// user may have changed it first.
  Future<bool> _run(
    Future<ClientPlanDetails> Function() call,
    String success,
  ) async {
    setState(() => _isBusy = true);
    try {
      final details = await call();
      if (!mounted) {
        return true;
      }
      setState(() => _details = details);
      _showMessage(success);
      return true;
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
        await _load();
      }
      return false;
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
  }

  Future<void> _accept(ClientPlanListItem item) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Prihvatanje zahtjeva',
      message:
          'Da li ste sigurni da želite prihvatiti zahtjev klijenta '
          '${item.clientName} za plan „${item.planName}”? Klijent dobija '
          'svoju kopiju plana i e-mail.',
      confirmLabel: 'Prihvati',
    );
    if (!confirmed || !mounted) {
      return;
    }
    await _run(
      () => widget.service.accept(widget.id),
      'Zahtjev je prihvaćen. Klijent je obaviješten e-mailom.',
    );
  }

  Future<void> _reject(ClientPlanListItem item) async {
    final done = await showReasonDialog(
      context,
      title: 'Odbijanje zahtjeva',
      intro:
          'Klijent ${item.clientName} dobija e-mail s razlogom. Uplaćeni '
          'iznos od ${PriceFormat.format(item.amount)} bit će mu vraćen u '
          'cijelosti.',
      submitLabel: 'Odbij zahtjev',
      onSubmit: (reason) => widget.service.reject(widget.id, reason),
    );
    if (!done || !mounted) {
      // Also after closing: the status may have changed in the meantime.
      await _load();
      return;
    }
    _showMessage('Zahtjev je odbijen. Klijentu je vraćen uplaćeni iznos.');
    await _load();
  }

  Future<void> _cancel(ClientPlanListItem item) async {
    final refundText = item.isPaid
        ? 'Uplaćeni iznos od ${PriceFormat.format(item.amount)} bit će '
              'vraćen u cijelosti.'
        : 'Plan nije plaćen, pa povrat nije potreban.';
    final done = await showReasonDialog(
      context,
      title: 'Otkazivanje plana',
      intro: [
        'Otkazivanje se ne može poništiti.',
        refundText,
        if (widget.isTrainer) 'Klijent dobija e-mail s razlogom.',
      ].join(' '),
      submitLabel: 'Otkaži plan',
      onSubmit: (reason) => widget.service.cancel(widget.id, reason),
    );
    if (!mounted) {
      return;
    }
    if (done) {
      _showMessage(
        item.isPaid
            ? 'Plan je otkazan. Uplaćeni iznos je vraćen.'
            : 'Plan je otkazan.',
      );
    }
    await _load();
  }

  Future<void> _complete() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Završetak plana',
      message: 'Da li ste sigurni da želite označiti plan kao završen?',
      confirmLabel: 'Završi plan',
    );
    if (!confirmed || !mounted) {
      return;
    }
    await _run(
      () => widget.service.complete(widget.id),
      'Plan je označen kao završen.',
    );
  }

  Future<void> _rate(ClientPlanListItem item) async {
    final done = await showReviewDialog(
      context,
      trainerName: item.trainerName,
      onSubmit: (rating, comment) async {
        final details = await widget.service.review(widget.id, rating, comment);
        if (mounted) {
          setState(() => _details = details);
        }
      },
    );
    if (!mounted) {
      return;
    }
    if (done) {
      _showMessage('Vaša ocjena trenera je sačuvana.');
    } else {
      // Also after closing: the plan may have been rated in the meantime.
      await _load();
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: PageAppBar(title: widget.title),
      body: _buildBody(Theme.of(context)),
    );
  }

  Widget _buildBody(ThemeData theme) {
    final details = _details;
    final error = _error;
    if (details == null) {
      return error == null
          ? const Center(child: CircularProgressIndicator())
          : LoadErrorView(message: error, onRetry: _load);
    }

    final item = details.item;
    final period = item.startDate != null && item.endDate != null
        ? '${formatDate(item.startDate!)} – ${formatDate(item.endDate!)}'
        : 'Određuje se prihvatanjem zahtjeva';

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Text(item.planName, style: theme.textTheme.titleLarge),
        const SizedBox(height: 8),
        _line('Status', ClientPlanStatuses.label(item.status)),
        _line('Trener', item.trainerName),
        _line('Klijent', item.clientName),
        _line('Period', period),
        _line(
          'Plaćanje',
          item.isRefunded
              ? 'Vraćeno ${PriceFormat.format(item.refundedAmount)}'
              : item.isPaid
              ? 'Plaćeno ${PriceFormat.format(item.amount)}'
              : 'Nije plaćeno',
        ),
        _line('Zahtjev poslan', formatDateTime(item.createdAt)),
        const SizedBox(height: 16),
        _buildActions(item),
        if (details.review != null) ..._buildReview(theme, details.review!),
        const SizedBox(height: 24),
        Text('Historija statusa', style: theme.textTheme.titleMedium),
        const SizedBox(height: 8),
        if (details.history.isEmpty)
          const Text('Status plana još nije mijenjan.'),
        for (final change in details.history) _buildChange(theme, change),
      ],
    );
  }

  List<Widget> _buildReview(ThemeData theme, ClientPlanReview review) => [
    const SizedBox(height: 24),
    Text('Ocjena trenera', style: theme.textTheme.titleMedium),
    const SizedBox(height: 8),
    Semantics(
      label: 'Ocjena ${review.rating} od ${Validators.ratingMax}',
      child: Row(
        children: [
          for (
            var stars = Validators.ratingMin;
            stars <= Validators.ratingMax;
            stars++
          )
            Icon(
              stars <= review.rating ? Icons.star : Icons.star_border,
              color: stars <= review.rating
                  ? theme.colorScheme.tertiary
                  : theme.colorScheme.outline,
            ),
        ],
      ),
    ),
    if (review.comment != null) Text(review.comment!),
    Text(formatDateTime(review.createdAt), style: theme.textTheme.bodySmall),
  ];

  Widget _line(String label, String value) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 2),
    child: Text.rich(
      TextSpan(
        children: [
          TextSpan(
            text: '$label: ',
            style: const TextStyle(fontWeight: FontWeight.w600),
          ),
          TextSpan(text: value),
        ],
      ),
    ),
  );

  Widget _buildChange(ThemeData theme, ClientPlanStatusChange change) {
    final who = change.changedByRole == AppRoles.admin
        ? '${change.changedByName} (administrator)'
        : change.changedByName;
    return ListTile(
      contentPadding: EdgeInsets.zero,
      title: Text(
        '${ClientPlanStatuses.label(change.fromStatus)} → '
        '${ClientPlanStatuses.label(change.toStatus)}',
      ),
      subtitle: Text(
        [
          '$who · ${formatDateTime(change.changedAt)}',
          if (change.reason != null) 'Razlog: ${change.reason}',
        ].join('\n'),
      ),
      isThreeLine: change.reason != null,
    );
  }

  Widget _buildActions(ClientPlanListItem item) {
    final status = item.status;
    final isPending = status == ClientPlanStatuses.pending;
    final isConfirmed = status == ClientPlanStatuses.confirmed;
    final isOpen = isPending || isConfirmed;
    final closedReason =
        'Plan je već ${status == ClientPlanStatuses.cancelled ? 'otkazan' : 'završen'}.';
    final end = item.endDate;

    String? completeReason() {
      if (_isBusy) {
        return _busyReason;
      }
      if (!isConfirmed) {
        return isOpen
            ? 'Plan se može završiti tek nakon što trener prihvati zahtjev.'
            : closedReason;
      }
      return item.canCompleteToday || end == null
          ? null
          : 'Plan se može završiti tek nakon ${formatDate(end)}';
    }

    final cancelReason = _isBusy ? _busyReason : (isOpen ? null : closedReason);
    final decideReason = _isBusy
        ? _busyReason
        : (isPending ? null : 'Zahtjev je već obrađen.');
    final completeDisabled = completeReason();

    String? rateReason() {
      if (_isBusy) {
        return _busyReason;
      }
      if (_details?.review != null) {
        return 'Ovaj plan ste već ocijenili.';
      }
      if (status == ClientPlanStatuses.cancelled) {
        return 'Otkazan plan nije moguće ocijeniti.';
      }
      return isOpen
          ? 'Trenera možete ocijeniti nakon što plan bude završen.'
          : null;
    }

    return Wrap(
      spacing: 8,
      runSpacing: 8,
      children: [
        if (widget.isTrainer) ...[
          _action('Prihvati', decideReason, () => _accept(item)),
          _action('Odbij', decideReason, () => _reject(item)),
        ],
        _action('Otkaži plan', cancelReason, () => _cancel(item)),
        _action('Završi plan', completeDisabled, _complete),
        if (!widget.isTrainer)
          _action('Ocijeni trenera', rateReason(), () => _rate(item)),
      ],
    );
  }

  Widget _action(
    String label,
    String? disabledReason,
    VoidCallback onPressed,
  ) => Tooltip(
    message: disabledReason ?? '',
    triggerMode: TooltipTriggerMode.tap,
    child: OutlinedButton(
      onPressed: disabledReason == null ? onPressed : null,
      child: Text(label),
    ),
  );
}
