import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter/foundation.dart';

/// The client's workout in progress, shared by the "Trening" card and the bar.
/// The server is the only place that knows it, so nothing is stored on the
/// phone. Only the answer to the latest request is taken over.
class ActiveWorkoutController extends ChangeNotifier {
  ActiveWorkoutController(this.service);

  final WorkoutService service;

  Workout? _active;
  String? _error;
  bool _isLoading = false;
  bool _isOpening = false;
  bool _isDisposed = false;
  int _latestRequest = 0;
  final _pageClosed = ValueNotifier<int>(0);
  final _recordsShown = ValueNotifier<int>(0);

  Workout? get active => _active;

  /// Why the last read failed; [active] then keeps its last known value.
  String? get error => _error;

  bool get isLoading => _isLoading;

  /// True while the workout is read again before it is opened.
  bool get isOpening => _isOpening;

  /// Changes every time the workout page is closed.
  Listenable get pageClosed => _pageClosed;

  /// Changes every time a finish screen with records opens.
  Listenable get recordsShown => _recordsShown;

  Future<void> refresh() async {
    if (_isDisposed) {
      return;
    }
    final request = ++_latestRequest;
    _isLoading = true;
    _error = null;
    // A caller may be in the middle of building, so listeners hear of it later.
    await null;
    _notify();
    try {
      final active = await service.active();
      if (request == _latestRequest) {
        _active = active;
      }
    } on ApiException catch (error) {
      if (request == _latestRequest) {
        _error = error.message;
      }
    } finally {
      if (request == _latestRequest) {
        _isLoading = false;
        _notify();
      }
    }
  }

  /// Takes over what is already known, such as a started or a finished
  /// workout, so an older answer cannot bring back the previous state.
  void replace(Workout? workout) {
    _latestRequest++;
    _active = workout;
    _error = null;
    _isLoading = false;
    _notify();
  }

  /// Reads the workout again before it is opened: it may have become forgotten,
  /// or been finished elsewhere. Answers null when there is none, or when it is
  /// already being opened.
  Future<Workout?> readForOpening() async {
    if (_isOpening || _isDisposed) {
      return null;
    }
    _isOpening = true;
    _notify();
    final request = ++_latestRequest;
    try {
      final active = await service.active();
      if (request == _latestRequest) {
        _active = active;
        _error = null;
      }
      return active;
    } finally {
      _isOpening = false;
      if (request == _latestRequest) {
        _isLoading = false;
      }
      _notify();
    }
  }

  void reportPageClosed() {
    if (!_isDisposed) {
      _pageClosed.value++;
    }
  }

  void reportRecords() {
    if (!_isDisposed) {
      _recordsShown.value++;
    }
  }

  void _notify() {
    if (!_isDisposed) {
      notifyListeners();
    }
  }

  @override
  void dispose() {
    _isDisposed = true;
    _pageClosed.dispose();
    _recordsShown.dispose();
    super.dispose();
  }
}
