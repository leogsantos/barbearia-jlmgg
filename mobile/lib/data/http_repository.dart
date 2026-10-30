import 'dart:async';
import 'dart:convert';
import 'package:http/http.dart' as http;
import '../models.dart';
import 'mock_repository.dart';
import 'repository.dart';

/// Fala com a API real (docs/api.md). Só o catálogo existe na API hoje (#22);
/// o resto (login, agendamentos, horários) continua no [MockRepository] até a #8 e a #23.
class HttpRepository implements BarbershopRepository {
  HttpRepository({required String baseUrl, required this.mock, http.Client? client})
      : _base = baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl,
        _client = client ?? http.Client();

  final String _base;
  final http.Client _client;
  final MockRepository mock;

  Future<dynamic> _get(String caminho) async {
    final http.Response r;
    try {
      r = await _client.get(Uri.parse('$_base$caminho')).timeout(const Duration(seconds: 10));
    } on TimeoutException {
      throw const ApiException('O servidor demorou para responder.');
    } catch (_) {
      throw const ApiException('Não foi possível falar com o servidor.');
    }
    if (r.statusCode == 401) throw const SessaoExpiradaException();
    if (r.statusCode >= 400) {
      throw ApiException(_mensagemDeErro(r) ?? 'Erro ${r.statusCode} no servidor.');
    }
    return jsonDecode(utf8.decode(r.bodyBytes));
  }

  // Formato de erro do contrato: { "erro": "..." }
  String? _mensagemDeErro(http.Response r) {
    try {
      final corpo = jsonDecode(utf8.decode(r.bodyBytes));
      return corpo is Map ? corpo['erro'] as String? : null;
    } catch (_) {
      return null;
    }
  }

  @override
  Future<List<Categoria>> categorias() async =>
      [for (final j in await _get('/api/categorias') as List) Categoria.fromJson(j)];

  @override
  Future<List<Servico>> servicos() async {
    final lista = [for (final j in await _get('/api/servicos') as List) Servico.fromJson(j)];
    mock.catalogoServicos = lista; // o agendamento de exemplo precisa dos mesmos ids da API
    return lista;
  }

  @override
  Future<List<Barbeiro>> barbeiros() async {
    final lista = [for (final j in await _get('/api/barbeiros') as List) Barbeiro.fromJson(j)];
    mock.catalogoBarbeiros = lista;
    return lista;
  }

  // ---- ainda sem endpoint na API: exemplo em memória ----

  @override
  Future<Usuario> login(String email, String senha) => mock.login(email, senha);

  @override
  Future<void> cadastrar({required String nome, required String email, required String telefone, required String senha}) =>
      mock.cadastrar(nome: nome, email: email, telefone: telefone, senha: senha);

  @override
  Future<void> esqueciSenha(String email) => mock.esqueciSenha(email);

  @override
  Future<void> redefinirSenha({required String email, required String codigo, required String novaSenha}) =>
      mock.redefinirSenha(email: email, codigo: codigo, novaSenha: novaSenha);

  @override
  Future<Set<String>> horariosOcupados(int barbeiroId, DateTime dia) => mock.horariosOcupados(barbeiroId, dia);

  @override
  Future<List<Agendamento>> meusAgendamentos() => mock.meusAgendamentos();

  @override
  Future<Agendamento> criarAgendamento({required int servicoId, required int barbeiroId, required DateTime dataHora}) =>
      mock.criarAgendamento(servicoId: servicoId, barbeiroId: barbeiroId, dataHora: dataHora);

  @override
  Future<Agendamento> alterarAgendamento(int id, {required int servicoId, required int barbeiroId, required DateTime dataHora}) =>
      mock.alterarAgendamento(id, servicoId: servicoId, barbeiroId: barbeiroId, dataHora: dataHora);

  @override
  Future<Agendamento> cancelarAgendamento(int id) => mock.cancelarAgendamento(id);
}
