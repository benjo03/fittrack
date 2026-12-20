import 'package:fittrack_shared/fittrack_shared.dart';

/// Bosnian names of the values the API sends as English identifiers.
abstract final class AdminLabels {
  static String role(String role) => switch (role) {
    AppRoles.admin => 'Administrator',
    AppRoles.trainer => 'Trener',
    AppRoles.client => 'Klijent',
    _ => role,
  };

  static String verificationStatus(String status) => switch (status) {
    TrainerVerificationStatuses.pending => 'Na čekanju',
    TrainerVerificationStatuses.verified => 'Verifikovan',
    TrainerVerificationStatuses.rejected => 'Odbijen',
    _ => status,
  };

  /// The roles of the filter on the users screen.
  static const roles = [AppRoles.admin, AppRoles.trainer, AppRoles.client];
}
