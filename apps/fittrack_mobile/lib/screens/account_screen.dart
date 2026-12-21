import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import '../photo/photo_picker.dart';
import 'change_password_page.dart';
import 'profile_edit_page.dart';

/// The profile of the signed in user: photo, data and the account actions.
class AccountScreen extends StatefulWidget {
  const AccountScreen({
    super.key,
    required this.session,
    required this.user,
    required this.profile,
    this.pickPhoto = pickPhotoFromGallery,
  });

  final SessionController session;
  final User user;
  final ProfileService profile;
  final PhotoPicker pickPhoto;

  @override
  State<AccountScreen> createState() => _AccountScreenState();
}

class _AccountScreenState extends State<AccountScreen> {
  bool _isLoggingOut = false;
  bool _isUploading = false;

  Future<void> _logout() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Odjava',
      message: 'Da li ste sigurni da se želite odjaviti?',
      confirmLabel: 'Odjavi se',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isLoggingOut = true);
    await widget.session.logout();
  }

  Future<void> _changePhoto() async {
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _isUploading = true);
    try {
      final photo = await widget.pickPhoto();
      if (photo == null) {
        return;
      }
      final user = await widget.profile.uploadPhoto(
        fileName: photo.fileName,
        bytes: photo.bytes,
      );
      widget.session.updateUser(user);
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(
          const SnackBar(content: Text('Slika profila je promijenjena.')),
        );
    } on ApiException catch (error) {
      messenger
        ..hideCurrentSnackBar()
        ..showSnackBar(SnackBar(content: Text(error.message)));
    } finally {
      if (mounted) {
        setState(() => _isUploading = false);
      }
    }
  }

  Future<void> _edit() => Navigator.of(context).push<void>(
    MaterialPageRoute(
      builder: (_) => ProfileEditPage(
        session: widget.session,
        user: widget.user,
        profile: widget.profile,
      ),
    ),
  );

  Future<void> _changePassword() => Navigator.of(context).push<void>(
    MaterialPageRoute(
      builder: (_) =>
          ChangePasswordPage(session: widget.session, profile: widget.profile),
    ),
  );

  Widget _detail(IconData icon, String label, String value) =>
      ListTile(leading: Icon(icon), title: Text(value), subtitle: Text(label));

  @override
  Widget build(BuildContext context) {
    final user = widget.user;
    final bio = user.bio;
    final gender = user.gender;
    final dateOfBirth = user.dateOfBirth;
    final height = user.heightCm;
    final initials =
        '${user.firstName.characters.firstOrNull ?? ''}'
                '${user.lastName.characters.firstOrNull ?? ''}'
            .toUpperCase();

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Center(
          child: UserAvatar(
            service: widget.profile,
            imageUrl: user.profileImageUrl,
            initials: initials,
            size: 96,
          ),
        ),
        const SizedBox(height: 8),
        Center(
          child: _isUploading
              ? const Tooltip(
                  message: 'Slika se šalje.',
                  child: TextButton(
                    onPressed: null,
                    child: Text('Promijeni sliku'),
                  ),
                )
              : TextButton.icon(
                  onPressed: _changePhoto,
                  icon: const Icon(Icons.photo_library_outlined),
                  label: const Text('Promijeni sliku'),
                ),
        ),
        const SizedBox(height: 8),
        _detail(Icons.badge_outlined, 'Ime i prezime', user.fullName),
        _detail(Icons.person_outline, 'Korisničko ime', user.username),
        _detail(Icons.mail_outline, 'E-mail', user.email),
        _detail(
          Icons.phone_outlined,
          'Telefon',
          user.phoneNumber ?? 'Nije unesen',
        ),
        if (user.role == AppRoles.client) ...[
          _detail(
            Icons.wc_outlined,
            'Spol',
            gender == null ? 'Nije unesen' : Genders.label(gender),
          ),
          _detail(
            Icons.cake_outlined,
            'Datum rođenja',
            dateOfBirth == null ? 'Nije unesen' : formatDate(dateOfBirth),
          ),
          _detail(
            Icons.height,
            'Visina',
            height == null ? 'Nije unesena' : '$height cm',
          ),
        ],
        if (bio != null) _detail(Icons.notes, 'Biografija', bio),
        const SizedBox(height: 16),
        OutlinedButton.icon(
          onPressed: _edit,
          icon: const Icon(Icons.edit_outlined),
          label: const Text('Uredi profil'),
        ),
        const SizedBox(height: 8),
        OutlinedButton.icon(
          onPressed: _changePassword,
          icon: const Icon(Icons.lock_outline),
          label: const Text('Izmijeni lozinku'),
        ),
        const SizedBox(height: 16),
        DisabledWithReasonButton(
          onPressed: _logout,
          disabledReason: _isLoggingOut ? 'Odjava je u toku.' : null,
          child: const Text('Odjava'),
        ),
      ],
    );
  }
}
