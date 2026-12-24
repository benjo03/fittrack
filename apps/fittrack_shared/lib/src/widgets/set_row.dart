import 'package:flutter/semantics.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// One column of a set table: the header text and how much width it gets.
class SetColumn {
  const SetColumn(this.label, {this.flex = 1});

  final String label;
  final int flex;
}

/// The header above the rows of [SetRow]. It uses the same columns, so the
/// labels sit above their fields.
class SetTableHeader extends StatelessWidget {
  const SetTableHeader({
    super.key,
    required this.columns,
    this.numberLabel = 'Serija',
  });

  final List<SetColumn> columns;
  final String numberLabel;

  @override
  Widget build(BuildContext context) {
    final style = Theme.of(context).textTheme.labelSmall;

    return ExcludeSemantics(
      child: Row(
        children: [
          SizedBox(
            width: SetRow.numberWidth,
            child: Text(numberLabel, style: style, textAlign: TextAlign.center),
          ),
          for (final column in columns) ...[
            const SizedBox(width: SetRow.gap),
            Expanded(
              flex: column.flex,
              child: Text(
                column.label,
                style: style,
                textAlign: TextAlign.center,
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
              ),
            ),
          ],
          // The space the row keeps free at its end.
          const SizedBox(width: SetRow.gap),
        ],
      ),
    );
  }
}

/// One compact row of a set table: a number chip that switches the set type,
/// the cells of the screen (for example reps and RIR, or weight and reps) and a
/// swipe to the left that removes the row. The screen shows the undo.
///
/// Drag reordering is left to the list that holds the rows, and
/// [accessibilityActions] give screen readers the move and remove actions.
class SetRow extends StatelessWidget {
  const SetRow({
    super.key,
    required this.dismissKey,
    required this.numberLabel,
    required this.isWarmUp,
    required this.onToggleType,
    required this.columns,
    required this.cells,
    required this.canRemove,
    required this.onRemove,
    required this.onRemoveBlocked,
    this.footer,
    this.error,
    this.accessibilityActions = const {},
  }) : assert(columns.length == cells.length);

  static const numberWidth = 44.0;
  static const gap = 8.0;

  /// A key that stays the same while the row exists.
  final Key dismissKey;

  /// What the chip shows: the set number, or `W` for a warm-up.
  final String numberLabel;
  final bool isWarmUp;
  final VoidCallback onToggleType;
  final List<SetColumn> columns;
  final List<Widget> cells;
  final bool canRemove;

  /// Called after the row was swiped away; the screen must drop the row.
  final VoidCallback onRemove;

  /// Called when a swipe is refused because [canRemove] is false.
  final VoidCallback onRemoveBlocked;

  /// A further control of the set, on its own line under the cells.
  final Widget? footer;

  /// The message under the row, for example a validation error.
  final String? error;

  /// Names and actions for screen readers, for example "Pomjeri gore".
  final Map<String, VoidCallback> accessibilityActions;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;

    final row = ColoredBox(
      color: scheme.surfaceContainerHighest,
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 4),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                SizedBox(
                  width: numberWidth,
                  child: Center(child: _buildChip(theme)),
                ),
                for (var i = 0; i < cells.length; i++) ...[
                  const SizedBox(width: gap),
                  Expanded(flex: columns[i].flex, child: cells[i]),
                ],
                const SizedBox(width: gap),
              ],
            ),
            if (footer case final control?)
              Padding(
                padding: const EdgeInsets.only(left: numberWidth + gap),
                child: Align(alignment: Alignment.centerLeft, child: control),
              ),
            if (error case final message?)
              Padding(
                padding: const EdgeInsets.only(top: 4, left: numberWidth),
                child: Text(
                  message,
                  style: theme.textTheme.bodySmall?.copyWith(
                    color: scheme.error,
                  ),
                ),
              ),
          ],
        ),
      ),
    );

    return Semantics(
      customSemanticsActions: {
        for (final entry in accessibilityActions.entries)
          CustomSemanticsAction(label: entry.key): entry.value,
      },
      child: Dismissible(
        key: dismissKey,
        direction: DismissDirection.endToStart,
        confirmDismiss: (_) async {
          if (!canRemove) {
            onRemoveBlocked();
          }
          return canRemove;
        },
        onDismissed: (_) => onRemove(),
        background: ColoredBox(
          color: scheme.errorContainer,
          child: Align(
            alignment: Alignment.centerRight,
            child: Padding(
              padding: const EdgeInsets.only(right: 16),
              child: Icon(Icons.delete_outline, color: scheme.onErrorContainer),
            ),
          ),
        ),
        child: row,
      ),
    );
  }

  Widget _buildChip(ThemeData theme) {
    final scheme = theme.colorScheme;
    final background = isWarmUp
        ? scheme.tertiaryContainer
        : scheme.secondaryContainer;
    final foreground = isWarmUp
        ? scheme.onTertiaryContainer
        : scheme.onSecondaryContainer;

    return Tooltip(
      message: isWarmUp
          ? 'Zagrijavanje. Dodirnite za radnu seriju.'
          : 'Radna serija. Dodirnite za zagrijavanje.',
      child: Semantics(
        button: true,
        label: isWarmUp
            ? 'Zagrijavanje, dodirnite za radnu seriju'
            : 'Serija $numberLabel, dodirnite za zagrijavanje',
        excludeSemantics: true,
        onTap: onToggleType,
        child: Material(
          color: background,
          shape: const CircleBorder(),
          child: InkWell(
            customBorder: const CircleBorder(),
            onTap: onToggleType,
            child: SizedBox.square(
              dimension: 36,
              child: Center(
                child: Text(
                  numberLabel,
                  style: theme.textTheme.titleSmall?.copyWith(
                    color: foreground,
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// A small whole-number field for a cell of [SetRow]. An invalid value shows
/// the error border only; the message belongs under the row.
///
/// A text field claims horizontal drags for itself, which would stop the swipe
/// that removes the row. So the field ignores raw touches and an outer detector
/// focuses it on a tap, which keeps the whole row swipeable.
class CompactNumberField extends StatefulWidget {
  const CompactNumberField({
    super.key,
    required this.initialValue,
    required this.onChanged,
    required this.semanticLabel,
    this.hint,
    this.hasError = false,
  });

  final int? initialValue;
  final ValueChanged<int?> onChanged;

  /// What a screen reader says for the field.
  final String semanticLabel;
  final String? hint;
  final bool hasError;

  @override
  State<CompactNumberField> createState() => _CompactNumberFieldState();
}

class _CompactNumberFieldState extends State<CompactNumberField> {
  late final _controller = TextEditingController(
    text: widget.initialValue?.toString() ?? '',
  );
  final _focus = FocusNode();

  @override
  void initState() {
    super.initState();
    _focus.addListener(_selectAllOnFocus);
  }

  @override
  void dispose() {
    _focus
      ..removeListener(_selectAllOnFocus)
      ..dispose();
    _controller.dispose();
    super.dispose();
  }

  /// A tap puts no caret in the field, so typing replaces the old number.
  void _selectAllOnFocus() {
    if (_focus.hasFocus) {
      _controller.selection = TextSelection(
        baseOffset: 0,
        extentOffset: _controller.text.length,
      );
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
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly],
            decoration: InputDecoration(
              isDense: true,
              hintText: widget.hint,
              contentPadding: const EdgeInsets.symmetric(
                horizontal: 4,
                vertical: 10,
              ),
              error: widget.hasError ? const SizedBox.shrink() : null,
            ),
            onChanged: (value) => widget.onChanged(int.tryParse(value.trim())),
          ),
        ),
      ),
    );
  }
}
