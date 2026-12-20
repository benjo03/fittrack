import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'app.dart';

void main() {
  if (ApiClient.configuredBaseUrl.isEmpty) {
    runApp(const MissingConfigurationApp(themeMode: ThemeMode.dark));
    return;
  }

  final client = ApiClient(baseUrl: ApiClient.configuredBaseUrl);
  final session = SessionController(
    client: client,
    authService: AuthService(client),
    storage: const SecureTokenStorage(),
    allowedRoles: const {AppRoles.trainer, AppRoles.client},
    roleRefusedMessage: mobileRolesMessage,
  );

  runApp(
    FitTrackMobileApp(
      session: session,
      accounts: AccountService(client),
      client: client,
    ),
  );
  session.restore();
}
