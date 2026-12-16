import 'dart:convert';

import 'package:fittrack_shared/fittrack_shared.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

const _registration = Registration(
  username: 'u',
  email: 'u@fittrack.test',
  password: 'p',
  confirmPassword: 'p',
  firstName: 'Ime',
  lastName: 'Prezime',
);

const _userJson = {
  'username': 'u',
  'email': 'u@fittrack.test',
  'firstName': 'Ime',
  'lastName': 'Prezime',
  'role': AppRoles.trainer,
  'phoneNumber': null,
  'bio': 'Trener.',
  'trainerVerificationStatus': TrainerVerificationStatuses.pending,
};

void main() {
  late List<http.Request> requests;

  AccountService serviceAnswering(http.Response response) {
    requests = [];
    return AccountService(
      ApiClient(
        baseUrl: 'http://api.test',
        httpClient: MockClient((request) async {
          requests.add(request);
          return response;
        }),
      ),
    );
  }

  Map<String, dynamic> sent() =>
      jsonDecode(requests.single.body) as Map<String, dynamic>;

  final created = http.Response(
    jsonEncode({'token': 't', 'user': _userJson}),
    201,
  );

  test('a client registration sends no role and no biography', () async {
    await serviceAnswering(created).registerClient(_registration);

    expect(requests.single.url.path, '/auth/register/client');
    expect(sent().keys, {
      'username',
      'email',
      'password',
      'confirmPassword',
      'firstName',
      'lastName',
      'phoneNumber',
    });
  });

  test('a trainer registration sends the biography', () async {
    final response = await serviceAnswering(created)
        .registerTrainer(_registration, bio: 'Trener.');

    expect(requests.single.url.path, '/auth/register/trainer');
    expect(sent()['bio'], 'Trener.');
    expect(response.user.bio, 'Trener.');
    expect(
      response.user.trainerVerificationStatus,
      TrainerVerificationStatuses.pending,
    );
  });

  test('a code request returns the answer of the server', () async {
    final answer = await serviceAnswering(
      http.Response('{"message": "Poslano."}', 200),
    ).requestPasswordCode('u@fittrack.test');

    expect(answer, 'Poslano.');
    expect(sent(), {'email': 'u@fittrack.test'});
  });

  test('a reset accepts an empty answer', () async {
    await serviceAnswering(http.Response('', 204)).resetPassword(
      email: 'u@fittrack.test',
      code: '000000',
      newPassword: 'p',
      confirmPassword: 'p',
    );

    expect(requests.single.url.path, '/auth/reset-password');
    expect(sent().keys, {'email', 'code', 'newPassword', 'confirmPassword'});
  });

  test('field errors of a refused registration are kept', () async {
    final service = serviceAnswering(
      http.Response('{"title": "x", "errors": {"email": ["Zauzet."]}}', 409),
    );

    await expectLater(
      service.registerClient(_registration),
      throwsA(
        isA<ApiException>().having((e) => e.fieldErrors['email'], 'email', [
          'Zauzet.',
        ]),
      ),
    );
  });
}
