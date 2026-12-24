import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// A compact number field of a set row. It is a whole number or, with
/// [isDecimal], a weight typed with a comma or a dot.
///
/// Like the shared `CompactNumberField`, the field ignores raw touches and an
/// outer detector focuses it, so the row stays swipeable. [onBlur] is called
/// when the field loses focus.
class WorkoutNumberField extends StatefulWidget {
  const WorkoutNumberField({
    super.key,
    required this.initialText,
    required this.onChanged,
    required this.onBlur,
    required this.semanticLabel,
    this.isDecimal = false,
    this.hint,
    this.label,
    this.hasError = false,
    this.focusRequest = 0,
  });

  final String initialText;
  final ValueChanged<String> onChanged;
  final VoidCallback onBlur;
  final String semanticLabel;
  final bool isDecimal;
  final String? hint;

  /// A short label that stays above the value, for a field that shares its
  /// column with another one.
  final String? label;
  final bool hasError;

  /// Raising this number moves the focus to the field.
  final int focusRequest;

  @override
  State<WorkoutNumberField> createState() => _WorkoutNumberFieldState();
}

class _WorkoutNumberFieldState extends State<WorkoutNumberField> {
  late final _controller = TextEditingController(text: widget.initialText);
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    _focus.addListener(_onFocusChanged);
  }

  /// Takes over a value the screen filled in, and a request for the focus.
  @override
  void didUpdateWidget(WorkoutNumberField oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.initialText != oldWidget.initialText &&
        widget.initialText != _controller.text) {
      _controller.text = widget.initialText;
    }
    if (widget.focusRequest != oldWidget.focusRequest) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) {
          _focus.requestFocus();
        }
      });
    }
  }

  @override
  void dispose() {
    _focus
      ..removeListener(_onFocusChanged)
      ..dispose();
    _controller.dispose();
    super.dispose();
  }

  void _onFocusChanged() {
    if (_focus.hasFocus) {
      _controller.selection = TextSelection(
        baseOffset: 0,
        extentOffset: _controller.text.length,
      );
    } else {
      widget.onBlur();
    }
  }

  @override
  Widget build(BuildContext context) {
    return Semantics(
      label: widget.semanticLabel,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: _focus.requestFocus,
        child: IgnorePointer(
          child: TextField(
            controller: _controller,
            focusNode: _focus,
            textAlign: TextAlign.center,
            keyboardType: widget.isDecimal
                ? const TextInputType.numberWithOptions(decimal: true)
                : TextInputType.number,
            inputFormatters: [
              FilteringTextInputFormatter.allow(
                widget.isDecimal ? RegExp(r'[0-9.,]') : RegExp(r'[0-9]'),
              ),
            ],
            decoration: InputDecoration(
              isDense: true,
              hintText: widget.hint,
              labelText: widget.label,
              floatingLabelBehavior: FloatingLabelBehavior.always,
              floatingLabelAlignment: FloatingLabelAlignment.center,
              contentPadding: EdgeInsets.symmetric(
                horizontal: widget.label == null ? 4 : 2,
                vertical: 10,
              ),
              error: widget.hasError ? const SizedBox.shrink() : null,
            ),
            onChanged: widget.onChanged,
          ),
        ),
      ),
    );
  }
}
