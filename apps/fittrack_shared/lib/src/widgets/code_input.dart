import 'dart:math';

import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../theme/code_input_theme.dart';

/// A numeric one-time code shown as one box per digit. It is a single text
/// field under the boxes, so typing, backspace, paste, autofill and screen
/// readers work as they do for any field. [controller] holds the digits.
class CodeInput extends StatefulWidget {
  const CodeInput({
    super.key,
    required this.controller,
    required this.label,
    this.length = 6,
    this.validator,
    this.forceErrorText,
    this.textInputAction,
  });

  final TextEditingController controller;
  final String label;
  final int length;
  final FormFieldValidator<String>? validator;
  final String? forceErrorText;
  final TextInputAction? textInputAction;

  @override
  State<CodeInput> createState() => _CodeInputState();
}

class _CodeInputState extends State<CodeInput> {
  static const _gap = 8.0;
  static const _minBoxHeight = 56.0;

  final _fieldKey = GlobalKey<FormFieldState<String>>();
  final _focusNode = FocusNode();

  @override
  void initState() {
    super.initState();
    widget.controller.addListener(_onEdited);
    _focusNode.addListener(_redraw);
  }

  @override
  void didUpdateWidget(CodeInput oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.controller != widget.controller) {
      oldWidget.controller.removeListener(_onEdited);
      widget.controller.addListener(_onEdited);
    }
  }

  @override
  void dispose() {
    widget.controller.removeListener(_onEdited);
    _focusNode.dispose();
    super.dispose();
  }

  void _redraw() => setState(() {});

  void _onEdited() {
    final value = widget.controller.value;
    final end = value.text.length;
    // Digits are only added and removed at the end, wherever the user tapped.
    if (value.selection.isCollapsed && value.selection.baseOffset != end) {
      widget.controller.selection = TextSelection.collapsed(offset: end);
      return;
    }
    final field = _fieldKey.currentState;
    if (field != null && field.value != value.text) {
      field.didChange(value.text);
    }
    _redraw();
  }

  @override
  Widget build(BuildContext context) {
    return FormField<String>(
      key: _fieldKey,
      initialValue: widget.controller.text,
      validator: widget.validator,
      forceErrorText: widget.forceErrorText,
      builder: (field) {
        final theme = Theme.of(context);
        final error = field.errorText;

        return Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            ExcludeSemantics(
              child: Text(widget.label, style: theme.textTheme.bodyLarge),
            ),
            const SizedBox(height: _gap),
            Stack(
              children: [
                ExcludeSemantics(child: _boxes(theme, error != null)),
                Positioned.fill(child: _input(theme)),
              ],
            ),
            if (error != null) ...[
              const SizedBox(height: _gap),
              Semantics(
                liveRegion: true,
                child: Text(
                  error,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: theme.colorScheme.error,
                  ),
                ),
              ),
            ],
          ],
        );
      },
    );
  }

  Widget _boxes(ThemeData theme, bool hasError) {
    final style = theme.extension<CodeInputTheme>()!;
    final digits = widget.controller.text;
    final active = min(digits.length, widget.length - 1);

    return Row(
      spacing: _gap,
      children: [
        for (var i = 0; i < widget.length; i++)
          Expanded(
            child: Container(
              key: ValueKey('code-box-$i'),
              constraints: const BoxConstraints(minHeight: _minBoxHeight),
              alignment: Alignment.center,
              decoration: BoxDecoration(
                border: Border.fromBorderSide(
                  hasError
                      ? style.errorBorder
                      : _focusNode.hasFocus && i == active
                      ? style.activeBorder
                      : style.enabledBorder,
                ),
                borderRadius: style.borderRadius,
              ),
              child: Text(
                i < digits.length ? digits[i] : '',
                style: style.digitStyle,
              ),
            ),
          ),
      ],
    );
  }

  /// Its text and selection are transparent, so only the boxes are seen. It is
  /// still painted, because the paste menu is positioned from what is painted.
  Widget _input(ThemeData theme) {
    final hidden = theme.colorScheme.surface.withValues(alpha: 0);

    return TextSelectionTheme(
      data: TextSelectionThemeData(
        selectionColor: hidden,
        selectionHandleColor: hidden,
      ),
      child: MergeSemantics(
        child: Semantics(
          label: '${widget.label}, ${widget.length} cifara',
          child: TextField(
            controller: widget.controller,
            focusNode: _focusNode,
            decoration: null,
            expands: true,
            maxLines: null,
            showCursor: false,
            style: theme.textTheme.bodySmall?.copyWith(color: hidden),
            keyboardType: TextInputType.number,
            textInputAction: widget.textInputAction,
            autofillHints: const [AutofillHints.oneTimeCode],
            autocorrect: false,
            enableSuggestions: false,
            inputFormatters: [_CodeFormatter(widget.length)],
          ),
        ),
      ),
    );
  }
}

/// Keeps digits only, at most [length]. A pasted code replaces whatever was
/// typed before, and may contain spaces or dashes.
class _CodeFormatter extends TextInputFormatter {
  _CodeFormatter(this.length);

  final int length;

  @override
  TextEditingValue formatEditUpdate(
    TextEditingValue oldValue,
    TextEditingValue newValue,
  ) {
    final digits = newValue.text.replaceAll(RegExp('[^0-9]'), '');
    final added = digits.startsWith(oldValue.text)
        ? digits.substring(oldValue.text.length)
        : digits;
    final source = added.length >= length ? added : digits;
    final text = source.substring(0, min(length, source.length));

    return TextEditingValue(
      text: text,
      selection: TextSelection.collapsed(offset: text.length),
    );
  }
}
