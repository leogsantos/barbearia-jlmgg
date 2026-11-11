import '../models.dart';

/// Erro de API com a mensagem do contrato (`{ "erro": "..." }`).
class ApiException implements Exception {
  final String mensagem;
  const ApiException(this.mensagem);
  @override
  String toString() => mensagem;
}

/// 401 com token: o app volta para o login.
class SessaoExpiradaException implements Exception {
  const SessaoExpiradaException();
}

/// Fronteira com a API: versão de exemplo (MockRepository) ou HTTP (HttpRepository).
abstract class BarbershopRepository {
  /// Esquece o login (token). A versão de exemplo não guarda nada.
  void sair() {}

  Future<Usuario> login(String email, String senha);
  Future<void> cadastrar({required String nome, required String email, required String telefone, required String senha});
  Future<void> esqueciSenha(String email);
  Future<void> redefinirSenha({required String email, required String codigo, required String novaSenha});

  Future<List<Categoria>> categorias();
  Future<List<Servico>> servicos();
  Future<List<Barbeiro>> barbeiros();

  /// Horários "HH:mm" já ocupados do barbeiro no dia (endpoint opcional do contrato).
  Future<Set<String>> horariosOcupados(int barbeiroId, DateTime dia);

  Future<List<Agendamento>> meusAgendamentos();
  Future<Agendamento> criarAgendamento({required int servicoId, required int barbeiroId, required DateTime dataHora});
  Future<Agendamento> alterarAgendamento(int id, {required int servicoId, required int barbeiroId, required DateTime dataHora});
  Future<Agendamento> cancelarAgendamento(int id);
}
