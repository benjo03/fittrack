import 'dart:io';
import 'dart:typed_data';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';
import 'package:printing/printing.dart';

import '../reports/report_documents.dart';
import '../reports/report_output.dart';

enum ReportType { revenue, userActivity }

/// The two PDF reports: parameters, a preview of the PDF, then save or print.
class ReportsScreen extends StatefulWidget {
  const ReportsScreen({
    super.key,
    required this.service,
    required this.users,
    this.output = const ReportOutput(),
    this.preview = pdfPreview,
    this.now = DateTime.now,
  });

  final ReportService service;

  /// Fills the trainer dropdown.
  final AdminUserService users;
  final ReportOutput output;

  /// Shows the bytes that are saved and printed. Tests replace it, because
  /// rendering a PDF needs the platform.
  final Widget Function(Uint8List bytes) preview;
  final DateTime Function() now;

  static const generateFirstReason = 'Prvo generišite izvještaj.';
  static const changedReason =
      'Parametri su promijenjeni. Generišite izvještaj ponovo.';
  static const generatingReason = 'Izvještaj se generiše.';
  static const invalidReason = 'Ispravite parametre.';
  static const busyReason = 'Sačekajte da se završi prethodna radnja.';
  static const savedMessage = 'Izvještaj je sačuvan.';
  static const saveFailedMessage =
      'Izvještaj nije sačuvan. Zatvorite fajl ako je otvoren u drugom programu '
      'i pokušajte ponovo.';
  static const generateFailedMessage =
      'Izvještaj nije napravljen. '
      'Pokušajte ponovo.';
  static const printFailedMessage = 'Štampanje nije uspjelo.';
  static const allTrainers = 'Svi treneri';

  /// The widest a previewed page gets; on a wider window it stays centered.
  static const previewPageMaxWidth = 760.0;

  static Widget pdfPreview(Uint8List bytes) => _Preview(bytes: bytes);

  @override
  State<ReportsScreen> createState() => _ReportsScreenState();
}

/// The parameters one PDF was made from.
typedef _Parameters = ({
  ReportType type,
  DateTime? from,
  DateTime? to,
  int? trainerId,
  String search,
});

typedef _Document = ({
  Uint8List bytes,
  String fileName,
  _Parameters parameters,
});

class _ReportsScreenState extends State<ReportsScreen> {
  static const _trainerPageSize = 100;

  final _search = TextEditingController();

  ReportType _type = ReportType.revenue;
  DateTime? _from;
  DateTime? _to;
  int? _trainerId;
  List<AdminUser> _trainers = const [];
  String? _trainersError;
  _Document? _document;
  String? _error;
  bool _isGenerating = false;
  bool _isBusy = false;
  int _generation = 0;

  @override
  void initState() {
    super.initState();
    // The last twelve months, ending today.
    final now = widget.now();
    _to = DateTime(now.year, now.month, now.day);
    final yearAgo = ReportValidators.addMonths(_to!, -12);
    _from = DateTime(yearAgo.year, yearAgo.month, yearAgo.day + 1);
    _loadTrainers();
  }

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  Future<void> _loadTrainers() async {
    setState(() => _trainersError = null);
    try {
      final trainers = <AdminUser>[];
      var page = 1;
      var totalPages = 1;
      while (page <= totalPages) {
        final result = await widget.users.list(
          page: page++,
          pageSize: _trainerPageSize,
          role: AppRoles.trainer,
        );
        trainers.addAll(result.items);
        totalPages = result.totalPages;
      }
      trainers.sort((a, b) => _trainerName(a).compareTo(_trainerName(b)));
      if (mounted) {
        setState(() => _trainers = trainers);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _trainersError = error.message);
      }
    }
  }

  // The username tells two trainers with the same name apart.
  static String _trainerName(AdminUser user) =>
      '${user.firstName} ${user.lastName} (${user.username})';

  _Parameters get _parameters => (
    type: _type,
    from: _from,
    to: _to,
    trainerId: _type == ReportType.revenue ? _trainerId : null,
    search: _type == ReportType.userActivity ? _search.text.trim() : '',
  );

  String? get _fromError => ReportValidators.from(_from);

  String? get _toError => ReportValidators.to(_from, _to);

  void _selectType(Set<ReportType> selected) {
    _generation++;
    setState(() {
      _type = selected.single;
      _document = null;
      _error = null;
      _isGenerating = false;
    });
  }

  Future<void> _generate() async {
    final parameters = _parameters;
    final generation = ++_generation;
    setState(() {
      _isGenerating = true;
      _document = null;
      _error = null;
    });
    try {
      final document = await _buildDocument(parameters);
      if (mounted && generation == _generation) {
        setState(() => _document = document);
      }
    } on ApiException catch (error) {
      if (mounted && generation == _generation) {
        setState(() => _error = _serverMessage(error));
      }
    } catch (error, stack) {
      // A response that cannot be read, a font or the PDF layout.
      FlutterError.reportError(
        FlutterErrorDetails(exception: error, stack: stack),
      );
      if (mounted && generation == _generation) {
        setState(() => _error = ReportsScreen.generateFailedMessage);
      }
    } finally {
      if (mounted && generation == _generation) {
        setState(() => _isGenerating = false);
      }
    }
  }

  // The field messages say what is wrong; the general one only that it is.
  static String _serverMessage(ApiException error) => error.fieldErrors.isEmpty
      ? error.message
      : error.fieldErrors.values.expand((messages) => messages).join('\n');

  Future<_Document> _buildDocument(_Parameters parameters) async {
    final from = parameters.from!;
    final to = parameters.to!;
    final period = '${formatApiDate(from)}_${formatApiDate(to)}';
    switch (parameters.type) {
      case ReportType.revenue:
        final trainer = _trainers
            .where((user) => user.id == parameters.trainerId)
            .firstOrNull;
        final report = await widget.service.revenue(
          from: from,
          to: to,
          trainerId: parameters.trainerId,
        );
        final pdf = await buildRevenueDocument(
          report,
          from: from,
          to: to,
          trainerName: trainer == null
              ? ReportsScreen.allTrainers
              : _trainerName(trainer),
        );
        return (
          bytes: await pdf.save(),
          fileName: 'fittrack-prihodi-$period.pdf',
          parameters: parameters,
        );
      case ReportType.userActivity:
        final report = await widget.service.userActivity(
          from: from,
          to: to,
          search: parameters.search,
        );
        final pdf = await buildUserActivityDocument(
          report,
          from: from,
          to: to,
          search: parameters.search,
        );
        return (
          bytes: await pdf.save(),
          fileName: 'fittrack-aktivnost-$period.pdf',
          parameters: parameters,
        );
    }
  }

  Future<void> _save(_Document document) => _runOutput(() async {
    final saved = await widget.output.save(document.bytes, document.fileName);
    return saved ? ReportsScreen.savedMessage : null;
  }, ReportsScreen.saveFailedMessage);

  Future<void> _print(_Document document) => _runOutput(() async {
    await widget.output.printDocument(document.bytes, document.fileName);
    return null;
  }, ReportsScreen.printFailedMessage);

  // [action] returns the message to show, or null for none.
  Future<void> _runOutput(
    Future<String?> Function() action,
    String failureMessage,
  ) async {
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _isBusy = true);
    String? message;
    try {
      message = await action();
    } catch (error, stack) {
      FlutterError.reportError(
        FlutterErrorDetails(exception: _loggable(error), stack: stack),
      );
      // The platform errors name system internals, so a fixed text is shown.
      message = failureMessage;
    } finally {
      if (mounted) {
        setState(() => _isBusy = false);
      }
    }
    if (message != null && mounted) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(message)));
    }
  }

  // A file error carries the chosen path, with the Windows user's name in it,
  // so only its kind and the system's error number are logged.
  static String _loggable(Object error) => error is FileSystemException
      ? 'FileSystemException, OS error ${error.osError?.errorCode}'
      : '${error.runtimeType}';

  Future<void> _pickDate({required bool isFrom}) async {
    final now = widget.now();
    final today = DateTime(now.year, now.month, now.day);
    final picked = await showDatePicker(
      context: context,
      initialDate: (isFrom ? _from : _to) ?? today,
      firstDate: ReportValidators.earliestDate,
      lastDate: today,
      helpText: isFrom ? 'Početni datum' : 'Završni datum',
    );
    if (picked != null && mounted) {
      setState(() => isFrom ? _from = picked : _to = picked);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Izvještaji'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Align(
              alignment: Alignment.centerLeft,
              child: SegmentedButton<ReportType>(
                segments: const [
                  ButtonSegment(
                    value: ReportType.revenue,
                    label: Text('Prihodi'),
                  ),
                  ButtonSegment(
                    value: ReportType.userActivity,
                    label: Text('Aktivnost korisnika'),
                  ),
                ],
                selected: {_type},
                onSelectionChanged: _selectType,
              ),
            ),
            const SizedBox(height: 16),
            _buildParameters(),
            const SizedBox(height: 16),
            _buildButtons(),
            const SizedBox(height: 16),
            Expanded(child: _buildBody(Theme.of(context))),
          ],
        ),
      ),
    );
  }

  Widget _buildParameters() => Wrap(
    spacing: 16,
    runSpacing: 16,
    children: [
      _dateField(isFrom: true),
      _dateField(isFrom: false),
      SizedBox(
        width: 360,
        child: _type == ReportType.revenue
            ? _trainerField()
            : TextFormField(
                controller: _search,
                maxLength: ReportValidators.maxSearchLength,
                decoration: const InputDecoration(
                  labelText: 'Pretraga po imenu ili korisničkom imenu',
                  counterText: '',
                ),
                onChanged: (_) => setState(() {}),
              ),
      ),
    ],
  );

  Widget _dateField({required bool isFrom}) {
    final label = isFrom ? 'Od' : 'Do';
    final value = isFrom ? _from : _to;
    return SizedBox(
      width: 240,
      child: InkWell(
        key: ValueKey('date-$label'),
        onTap: () => _pickDate(isFrom: isFrom),
        child: InputDecorator(
          isEmpty: value == null,
          decoration: InputDecoration(
            labelText: label,
            errorText: isFrom ? _fromError : _toError,
            errorMaxLines: 2,
            suffixIcon: value == null
                ? const Icon(Icons.calendar_today)
                : IconButton(
                    icon: const Icon(Icons.clear),
                    tooltip: 'Ukloni datum "$label"',
                    onPressed: () =>
                        setState(() => isFrom ? _from = null : _to = null),
                  ),
          ),
          child: value == null ? null : Text(formatDate(value)),
        ),
      ),
    );
  }

  Widget _trainerField() {
    final error = _trainersError;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        DropdownButtonFormField<int?>(
          initialValue: _trainerId,
          isExpanded: true,
          decoration: InputDecoration(
            labelText: 'Trener',
            errorText: error,
            errorMaxLines: 2,
          ),
          items: [
            const DropdownMenuItem<int?>(
              child: Text(ReportsScreen.allTrainers),
            ),
            for (final trainer in _trainers)
              DropdownMenuItem<int?>(
                value: trainer.id,
                child: Text(
                  _trainerName(trainer),
                  overflow: TextOverflow.ellipsis,
                ),
              ),
          ],
          onChanged: (id) => setState(() => _trainerId = id),
        ),
        if (error != null)
          TextButton(
            onPressed: _loadTrainers,
            child: const Text('Učitaj trenere ponovo'),
          ),
      ],
    );
  }

  Widget _buildButtons() {
    final document = _document;
    final generateReason = _isGenerating
        ? ReportsScreen.generatingReason
        : _fromError != null || _toError != null
        ? ReportsScreen.invalidReason
        : null;
    final outputReason = document == null
        ? ReportsScreen.generateFirstReason
        : document.parameters != _parameters
        ? ReportsScreen.changedReason
        : _isBusy
        ? ReportsScreen.busyReason
        : null;

    return Wrap(
      spacing: 12,
      runSpacing: 12,
      children: [
        DisabledWithReasonButton(
          onPressed: _generate,
          disabledReason: generateReason,
          child: const Text('Generiši'),
        ),
        DisabledWithReasonButton(
          onPressed: () => _save(document!),
          disabledReason: outputReason,
          child: const Text('Sačuvaj PDF'),
        ),
        DisabledWithReasonButton(
          onPressed: () => _print(document!),
          disabledReason: outputReason,
          child: const Text('Štampaj'),
        ),
      ],
    );
  }

  Widget _buildBody(ThemeData theme) {
    final error = _error;
    final document = _document;

    if (_isGenerating) {
      return const Center(child: CircularProgressIndicator());
    }
    if (error != null) {
      return Center(
        child: Text(error, style: TextStyle(color: theme.colorScheme.error)),
      );
    }
    if (document == null) {
      return const Center(
        child: Text('Odaberite parametre i kliknite "Generiši".'),
      );
    }
    return widget.preview(document.bytes);
  }
}

/// The pages of the PDF, without the buttons of the preview package.
class _Preview extends StatefulWidget {
  const _Preview({required this.bytes});

  final Uint8List bytes;

  @override
  State<_Preview> createState() => _PreviewState();
}

class _PreviewState extends State<_Preview> {
  // One function for the life of the bytes: a new one would render them again.
  Uint8List _layout(Object? format) => widget.bytes;

  @override
  Widget build(BuildContext context) => PdfPreview(
    key: ObjectKey(widget.bytes),
    build: _layout,
    useActions: false,
    maxPageWidth: ReportsScreen.previewPageMaxWidth,
  );
}
