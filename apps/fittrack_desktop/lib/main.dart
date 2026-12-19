import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'app.dart';

void main() {
  if (ApiClient.configuredBaseUrl.isEmpty) {
    runApp(const MissingConfigurationApp(themeMode: ThemeMode.light));
    return;
  }

  final client = ApiClient(baseUrl: ApiClient.configuredBaseUrl);
  final session = SessionController(
    client: client,
    authService: AuthService(client),
    storage: const SecureTokenStorage(),
    allowedRoles: const {AppRoles.admin},
    roleRefusedMessage: adminOnlyMessage,
  );

  runApp(FitTrackDesktopApp(session: session, client: client));
  session.restore();
}
