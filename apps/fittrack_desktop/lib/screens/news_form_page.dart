import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'date_time_picker.dart';
import 'image_picker.dart';

/// Add or edit one news item with its image. Closes with the saved item.
class NewsFormPage extends StatefulWidget {
  const NewsFormPage({
    super.key,
    required this.service,
    required this.pickImage,
    this.pickDateTime = pickLocalDateTime,
    this.news,
  });

  final NewsService service;
  final ImagePicker pickImage;
  final DateTimePicker pickDateTime;

  /// The item to edit; null adds a new one.
  final NewsDetails? news;

  @override
  State<NewsFormPage> createState() => _NewsFormPageState();
}

class _NewsFormPageState extends State<NewsFormPage> with ServerForm {
  static const _formWidth = 640.0;

  /// The image preview takes at most half of the form width.
  static const _previewShare = 0.5;
  static const _previewAspectRatio = 16 / 9;

  static const _shownFields = {'title', 'content', 'publishedAt', 'file'};

  late final _title = TextEditingController(text: widget.news?.title);
  late final _content = TextEditingController(text: widget.news?.content);
  late DateTime? _publishedAt = widget.news?.publishedAt.toLocal();

  PickedImage? _image;
  String? _pickerError;

  /// Set once the item exists on the server, so a retry after a failed image
  /// upload changes it instead of adding a second one.
  int? _savedId;

  @override
  void dispose() {
    _title.dispose();
    _content.dispose();
    super.dispose();
  }

  Future<void> _chooseImage() async {
    try {
      final picked = await widget.pickImage();
      if (picked != null && mounted) {
        setState(() {
          _image = picked;
          _pickerError = null;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _pickerError = error.message);
      }
    }
  }

  Future<void> _chooseTime(FormFieldState<DateTime> field) async {
    final picked = await widget.pickDateTime(
      context,
      _publishedAt ?? DateTime.now(),
    );
    if (picked != null && mounted) {
      setState(() => _publishedAt = picked);
      field.didChange(picked);
    }
  }

  Future<void> _submit() => submitForm(_shownFields, () async {
    final id = _savedId ?? widget.news?.id;
    var saved = id == null
        ? await widget.service.create(
            title: _title.text.trim(),
            content: _content.text.trim(),
            publishedAt: _publishedAt!,
          )
        : await widget.service.update(
            id,
            title: _title.text.trim(),
            content: _content.text.trim(),
            publishedAt: _publishedAt!,
          );
    _savedId = saved.id;

    final image = _image;
    if (image != null) {
      saved = await widget.service.uploadImage(
        saved.id,
        fileName: image.name,
        bytes: image.bytes,
      );
    }
    if (mounted) {
      Navigator.of(context).pop(saved);
    }
  });

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final fileError = _pickerError ?? serverError('file');

    return Scaffold(
      appBar: PageAppBar(
        title: widget.news == null ? 'Nova vijest' : 'Izmjena vijesti',
        blockedReason: isSending ? 'Spremanje je u toku.' : null,
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: _formWidth),
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: Form(
              key: formKey,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  TextFormField(
                    controller: _title,
                    autofocus: true,
                    decoration: const InputDecoration(
                      labelText: 'Naslov',
                      helperText:
                          'Obavezan, najviše ${NewsValidators.titleMaxLength} znakova.',
                    ),
                    validator: NewsValidators.title,
                    forceErrorText: serverError('title'),
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    controller: _content,
                    minLines: 6,
                    maxLines: 14,
                    decoration: const InputDecoration(
                      labelText: 'Tekst',
                      alignLabelWithHint: true,
                      helperText:
                          'Obavezan, najviše ${NewsValidators.contentMaxLength} znakova.',
                    ),
                    validator: NewsValidators.content,
                    forceErrorText: serverError('content'),
                  ),
                  const SizedBox(height: 16),
                  _buildPublishedAt(),
                  const SizedBox(height: 24),
                  Text('Slika', style: theme.textTheme.titleSmall),
                  const SizedBox(height: 8),
                  _buildImageSection(theme, fileError),
                  const SizedBox(height: 24),
                  SubmitButton(
                    label: 'Sačuvaj',
                    onPressed: _submit,
                    isSending: isSending,
                    sendingReason: 'Spremanje je u toku.',
                    error: formError,
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildPublishedAt() => FormField<DateTime>(
    initialValue: _publishedAt,
    validator: NewsValidators.publishedAt,
    forceErrorText: serverError('publishedAt'),
    builder: (field) {
      final value = _publishedAt;
      return InkWell(
        key: const ValueKey('published-at'),
        onTap: isSending ? null : () => _chooseTime(field),
        child: InputDecorator(
          decoration: InputDecoration(
            labelText: 'Datum i vrijeme objave',
            helperText: 'Buduće vrijeme zakazuje objavu.',
            errorText: field.errorText,
            suffixIcon: const Icon(Icons.calendar_month_outlined),
          ),
          child: Text(
            value == null ? 'Odaberite datum i vrijeme' : formatDateTime(value),
          ),
        ),
      );
    },
  );

  Widget _buildImageSection(ThemeData theme, String? fileError) {
    final image = _image;
    final current = widget.news?.imageUrl;

    return LayoutBuilder(
      builder: (context, constraints) {
        final previewWidth = constraints.maxWidth * _previewShare;
        final previewHeight = previewWidth / _previewAspectRatio;
        final pixelRatio = MediaQuery.devicePixelRatioOf(context);

        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (image != null)
              ClipRRect(
                borderRadius: BorderRadius.circular(8),
                child: Image.memory(
                  image.bytes,
                  key: const ValueKey('picked-image'),
                  width: previewWidth,
                  height: previewHeight,
                  fit: BoxFit.cover,
                  cacheWidth: (previewWidth * pixelRatio).round(),
                  errorBuilder: (_, _, _) => SizedBox(
                    width: previewWidth,
                    height: previewHeight,
                    child: const Center(child: Icon(Icons.broken_image)),
                  ),
                ),
              )
            else if (current != null)
              NewsImage(
                service: widget.service,
                imageUrl: current,
                width: previewWidth,
                height: previewHeight,
              ),
            if (image != null || current != null) const SizedBox(height: 12),
            Row(
              children: [
                OutlinedButton.icon(
                  onPressed: isSending ? null : _chooseImage,
                  icon: const Icon(Icons.image_outlined),
                  label: Text(
                    image != null || current != null
                        ? 'Promijeni sliku'
                        : 'Odaberi sliku',
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    image?.name ?? 'PNG, JPEG ili WebP.',
                    overflow: TextOverflow.ellipsis,
                    style: theme.textTheme.bodySmall,
                  ),
                ),
              ],
            ),
            if (fileError != null)
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: Text(
                  fileError,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.error,
                  ),
                ),
              ),
          ],
        );
      },
    );
  }
}
