import '../api/api_exception.dart';
import '../formatting/date_format.dart';

/// Purchase states, equal to the ones the API puts into responses.
abstract final class ClientPlanStatuses {
  static const pending = 'Pending';
  static const confirmed = 'Confirmed';
  static const cancelled = 'Cancelled';
  static const completed = 'Completed';

  static const all = [pending, confirmed, cancelled, completed];

  /// The word shown to the user.
  static String label(String status) => switch (status) {
    pending => 'Na čekanju',
    confirmed => 'Potvrđen',
    cancelled => 'Otkazan',
    completed => 'Završen',
    _ => status,
  };
}

/// One row of a list of purchases. [id] is only for calls; screens never show it.
class ClientPlanListItem {
  const ClientPlanListItem({
    required this.id,
    required this.planName,
    required this.trainerName,
    required this.clientName,
    required this.status,
    required this.isPaid,
    required this.amount,
    required this.refundedAmount,
    required this.createdAt,
    this.startDate,
    this.endDate,
  });

  /// Throws [ApiException] when the response does not have the expected fields.
  factory ClientPlanListItem.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'id': final int id,
          'planName': final String planName,
          'trainerName': final String trainerName,
          'clientName': final String clientName,
          'status': final String status,
          'isPaid': final bool isPaid,
          'amount': final num amount,
          'refundedAmount': final num refundedAmount,
          'createdAt': final String createdAt,
        } =>
          ClientPlanListItem(
            id: id,
            planName: planName,
            trainerName: trainerName,
            clientName: clientName,
            status: status,
            isPaid: isPaid,
            amount: amount.toDouble(),
            refundedAmount: refundedAmount.toDouble(),
            createdAt: parseServerTime(createdAt),
            startDate: _date(json['startDate']),
            endDate: _date(json['endDate']),
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final int id;
  final String planName;
  final String trainerName;
  final String clientName;
  final String status;

  /// True while the payment is completed and not refunded.
  final bool isPaid;
  final double amount;
  final double refundedAmount;
  final DateTime createdAt;
  final DateTime? startDate;
  final DateTime? endDate;

  bool get isRefunded => refundedAmount > 0;

  /// A plan can be completed on the day after its last day.
  bool get canCompleteToday {
    final end = endDate;
    if (end == null) {
      return false;
    }
    final now = DateTime.now().toUtc();
    final today = DateTime(now.year, now.month, now.day);
    return today.isAfter(end);
  }

  static DateTime? _date(Object? value) {
    if (value is! String) {
      return null;
    }
    final parts = value.split('-');
    return DateTime(
      int.parse(parts[0]),
      int.parse(parts[1]),
      int.parse(parts[2]),
    );
  }
}

/// One line of the status history: who changed it, when and why.
class ClientPlanStatusChange {
  const ClientPlanStatusChange({
    required this.fromStatus,
    required this.toStatus,
    required this.changedByName,
    required this.changedByRole,
    required this.changedAt,
    this.reason,
  });

  factory ClientPlanStatusChange.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'fromStatus': final String fromStatus,
          'toStatus': final String toStatus,
          'changedByName': final String changedByName,
          'changedByRole': final String changedByRole,
          'changedAt': final String changedAt,
        } =>
          ClientPlanStatusChange(
            fromStatus: fromStatus,
            toStatus: toStatus,
            changedByName: changedByName,
            changedByRole: changedByRole,
            changedAt: parseServerTime(changedAt),
            reason: json['reason'] is String ? json['reason'] as String : null,
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final String fromStatus;
  final String toStatus;
  final String changedByName;
  final String changedByRole;
  final DateTime changedAt;
  final String? reason;
}

/// A workout of the personal copy, to start a logged workout from. [id] is only
/// for calls.
class ClientPlanWorkout {
  const ClientPlanWorkout({
    required this.id,
    required this.name,
    required this.exerciseCount,
  });

  factory ClientPlanWorkout.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {
          'id': final int id,
          'name': final String name,
          'exerciseCount': final int exerciseCount,
        } =>
          ClientPlanWorkout(id: id, name: name, exerciseCount: exerciseCount),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final int id;
  final String name;
  final int exerciseCount;
}

/// The client's rating of the trainer for one completed purchase.
class ClientPlanReview {
  const ClientPlanReview({
    required this.rating,
    required this.createdAt,
    this.comment,
  });

  factory ClientPlanReview.fromJson(Map<String, dynamic> json) =>
      switch (json) {
        {'rating': final int rating, 'createdAt': final String createdAt} =>
          ClientPlanReview(
            rating: rating,
            createdAt: parseServerTime(createdAt),
            comment: json['comment'] is String
                ? json['comment'] as String
                : null,
          ),
        _ => throw const ApiException(ApiException.genericMessage),
      };

  final int rating;
  final DateTime createdAt;
  final String? comment;
}

/// A purchase with its history.
class ClientPlanDetails {
  const ClientPlanDetails({
    required this.item,
    required this.history,
    this.workouts = const [],
    this.review,
  });

  factory ClientPlanDetails.fromJson(Map<String, dynamic> json) {
    final history = json['history'];
    if (history is! List) {
      throw const ApiException(ApiException.genericMessage);
    }
    return ClientPlanDetails(
      item: ClientPlanListItem.fromJson(json),
      history: history
          .cast<Map<String, dynamic>>()
          .map(ClientPlanStatusChange.fromJson)
          .toList(),
      workouts: (json['workouts'] as List? ?? const [])
          .cast<Map<String, dynamic>>()
          .map(ClientPlanWorkout.fromJson)
          .toList(),
      review: switch (json['review']) {
        final Map<String, dynamic> review => ClientPlanReview.fromJson(review),
        _ => null,
      },
    );
  }

  final ClientPlanListItem item;
  final List<ClientPlanStatusChange> history;

  /// Filled only for the owning client while the plan is Confirmed.
  final List<ClientPlanWorkout> workouts;

  /// Null until the client has rated the completed plan.
  final ClientPlanReview? review;
}
