import 'dart:async';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:material_ui/material_ui.dart';

import 'admin_labels.dart';
import 'user_form_page.dart';

/// Search, filter by role, edit, activate and deactivate users.
class UsersScreen extends StatefulWidget {
  const UsersScreen({
    super.key,
    required this.service,
    required this.currentUsername,
  });

  final AdminUserService service;

  /// The signed-in admin, who cannot deactivate their own account.
  final String currentUsername;

  @override
  State<UsersScreen> createState() => _UsersScreenState();
}

class _UsersScreenState extends State<UsersScreen> {
  static const _pageSize = 10;
  static const _searchDelay = Duration(milliseconds: 350);

  final _search = TextEditingController();
  Timer? _searchTimer;

  PagedResult<AdminUser>? _result;
  String? _error;
  bool _isLoading = true;
  bool _isChanging = false;
  int _page = 1;
  int _loadCount = 0;
  String? _role;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _searchTimer?.cancel();
    _search.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final loadId = ++_loadCount;
    setState(() {
      _isLoading = true;
      _error = null;
    });
    try {
      final result = await widget.service.list(
        page: _page,
        pageSize: _pageSize,
        search: _search.text,
        role: _role,
      );
      if (!mounted || loadId != _loadCount) {
        return;
      }
      setState(() => _result = result);
    } on ApiException catch (error) {
      if (mounted && loadId == _loadCount) {
        setState(() => _error = error.message);
      }
    } finally {
      if (mounted && loadId == _loadCount) {
        setState(() => _isLoading = false);
      }
    }
  }

  void _onSearchChanged(String _) {
    _searchTimer?.cancel();
    _searchTimer = Timer(_searchDelay, _restartFromFirstPage);
  }

  void _restartFromFirstPage() {
    _page = 1;
    _load();
  }

  void _showMessage(String message) {
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(content: Text(message), behavior: SnackBarBehavior.floating),
      );
  }

  Future<void> _edit(AdminUser user) async {
    final message = await Navigator.of(context).push<String>(
      MaterialPageRoute(
        builder: (_) => UserFormPage(
          service: widget.service,
          user: user,
          isOwnAccount: user.username == widget.currentUsername,
        ),
      ),
    );
    if (!mounted) {
      return;
    }
    if (message != null) {
      _showMessage(message);
    }
    await _load();
  }

  Future<void> _setActive(AdminUser user, {required bool isActive}) async {
    final confirmed = await showConfirmDialog(
      context,
      title: isActive ? 'Aktiviranje korisnika' : 'Deaktiviranje korisnika',
      message: isActive
          ? 'Da li ste sigurni da želite aktivirati korisnika '
                '${user.fullName}? Korisnik će se ponovo moći prijaviti.'
          : 'Da li ste sigurni da želite deaktivirati korisnika '
                '${user.fullName}? Korisnik će biti odjavljen i neće se moći '
                'prijaviti.',
      confirmLabel: isActive ? 'Aktiviraj' : 'Deaktiviraj',
    );
    if (!confirmed || !mounted) {
      return;
    }

    setState(() => _isChanging = true);
    try {
      await widget.service.setActive(user.id, isActive: isActive);
      if (mounted) {
        _showMessage(
          isActive
              ? 'Korisnik ${user.fullName} je aktiviran.'
              : 'Korisnik ${user.fullName} je deaktiviran.',
        );
      }
    } on ApiException catch (error) {
      if (mounted) {
        _showMessage(error.message);
      }
    } finally {
      if (mounted) {
        setState(() => _isChanging = false);
        await _load();
      }
    }
  }

  void _goToPage(int page) {
    _page = page;
    _load();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: const PageAppBar(title: 'Korisnici'),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Wrap(
              spacing: 16,
              runSpacing: 12,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                SizedBox(
                  width: 320,
                  child: TextField(
                    controller: _search,
                    decoration: InputDecoration(
                      labelText:
                          'Pretraga po imenu, korisničkom imenu ili e-mailu',
                      prefixIcon: const Icon(Icons.search),
                      suffixIcon: _search.text.isEmpty
                          ? null
                          : IconButton(
                              icon: const Icon(Icons.clear),
                              tooltip: 'Očisti pretragu',
                              onPressed: () {
                                _search.clear();
                                _onSearchChanged('');
                              },
                            ),
                    ),
                    onChanged: _onSearchChanged,
                  ),
                ),
                SizedBox(
                  width: 220,
                  child: DropdownButtonFormField<String?>(
                    key: ValueKey('role-$_role'),
                    initialValue: _role,
                    isExpanded: true,
                    decoration: const InputDecoration(labelText: 'Uloga'),
                    items: [
                      const DropdownMenuItem<String?>(
                        value: null,
                        child: Text('Sve uloge'),
                      ),
                      for (final role in AdminLabels.roles)
                        DropdownMenuItem<String?>(
                          value: role,
                          child: Text(AdminLabels.role(role)),
                        ),
                    ],
                    onChanged: (value) {
                      _role = value;
                      _restartFromFirstPage();
                    },
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),
            Expanded(child: _buildBody(Theme.of(context))),
            _buildPager(),
          ],
        ),
      ),
    );
  }

  Widget _buildBody(ThemeData theme) {
    final result = _result;
    final error = _error;

    if (error != null && result == null) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(error, style: TextStyle(color: theme.colorScheme.error)),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: _load,
              child: const Text('Pokušaj ponovo'),
            ),
          ],
        ),
      );
    }
    if (result == null) {
      return const Center(child: CircularProgressIndicator());
    }
    if (result.items.isEmpty) {
      final isFiltered = _search.text.trim().isNotEmpty || _role != null;
      return Center(
        child: Text(
          isFiltered
              ? 'Nijedan korisnik ne odgovara pretrazi.'
              : 'Nema korisnika.',
          style: theme.textTheme.bodyLarge,
        ),
      );
    }

    return Column(
      children: [
        if (_isLoading) const LinearProgressIndicator(),
        Expanded(
          child: ListView.separated(
            itemCount: result.items.length,
            separatorBuilder: (_, _) => const Divider(height: 1),
            itemBuilder: (_, index) => _buildRow(result.items[index]),
          ),
        ),
      ],
    );
  }

  Widget _buildRow(AdminUser user) {
    final isSelf = user.username == widget.currentUsername;
    final toggleReason = _isChanging
        ? 'Izmjena je u toku.'
        : isSelf && user.isActive
        ? 'Ne možete deaktivirati vlastiti račun.'
        : null;
    final verification = user.trainerVerificationStatus;

    return ListTile(
      key: ValueKey('user-${user.id}'),
      title: Text(user.fullName),
      subtitle: Text(
        '${user.username} · ${user.email}\n'
        '${AdminLabels.role(user.role)}'
        '${verification == null ? '' : ' · ${AdminLabels.verificationStatus(verification)}'}'
        ' · ${user.isActive ? 'Aktivan' : 'Deaktiviran'}',
      ),
      isThreeLine: true,
      trailing: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          IconButton(
            icon: const Icon(Icons.edit_outlined),
            tooltip: 'Izmijeni',
            onPressed: () => _edit(user),
          ),
          IconButton(
            icon: Icon(
              user.isActive
                  ? Icons.person_off_outlined
                  : Icons.person_add_alt_outlined,
            ),
            tooltip:
                toggleReason ?? (user.isActive ? 'Deaktiviraj' : 'Aktiviraj'),
            onPressed: toggleReason == null
                ? () => _setActive(user, isActive: !user.isActive)
                : null,
          ),
        ],
      ),
    );
  }

  Widget _buildPager() {
    final result = _result;
    if (result == null || result.totalPages <= 1) {
      return const SizedBox(height: 8);
    }

    return Padding(
      padding: const EdgeInsets.only(top: 8),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          IconButton(
            icon: const Icon(Icons.chevron_left),
            tooltip: _page > 1 ? 'Prethodna stranica' : 'Ovo je prva stranica.',
            onPressed: _page > 1 && !_isLoading
                ? () => _goToPage(_page - 1)
                : null,
          ),
          Text('Stranica $_page od ${result.totalPages}'),
          IconButton(
            icon: const Icon(Icons.chevron_right),
            tooltip: _page < result.totalPages
                ? 'Sljedeća stranica'
                : 'Ovo je posljednja stranica.',
            onPressed: _page < result.totalPages && !_isLoading
                ? () => _goToPage(_page + 1)
                : null,
          ),
        ],
      ),
    );
  }
}
