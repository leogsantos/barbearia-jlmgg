import 'package:flutter/foundation.dart';
import 'data/http_repository.dart';
import 'data/mock_repository.dart';
import 'data/repository.dart';
import 'models.dart';

/// Estado global simples: repositório em uso e usuário logado.
class AppState extends ChangeNotifier {
  AppState(this.repo);

  final BarbershopRepository repo;
  Usuario? usuario;

  Future<void> entrar(String email, String senha) async {
    usuario = await repo.login(email, senha);
    notifyListeners();
  }

  void sair() {
    usuario = null;
    notifyListeners();
  }
}

/// Endereço da API: `--dart-define=API_URL=http://localhost:5174`.
/// Sem ele, o app usa só os dados de exemplo.
const _apiUrl = String.fromEnvironment('API_URL');

final app = AppState(
  _apiUrl.isEmpty ? MockRepository() : HttpRepository(baseUrl: _apiUrl, mock: MockRepository()),
);
