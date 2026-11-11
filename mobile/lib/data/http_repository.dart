import 'dart:async';
import 'dart:convert';
import 'package:http/http.dart' as http;
import '../models.dart';
import 'repository.dart';

/// Fala com a API real. O contrato está em docs/api.md.
class HttpRepository implements BarbershopRepository {
  HttpRepository({required String baseUrl, http.Client? client})
      : _base = baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl,
        _client = client ?? http.Client();

  final String _base;
  final http.Client _client;
  String? _token; // só em memória: fechar o app pede login de novo
  Usuario? _usuario;

  Future<http.Response> _enviar(String metodo, String caminho, [Object? corpo]) async {
    final req = http.Request(metodo, Uri.parse('$_base$caminho'));
    if (corpo != null) {
      req.headers['Content-Type'] = 'application/json';
      req.body = jsonEncode(corpo);
    }
    if (_token != null) req.headers['Authorization'] = 'Bearer $_token';

    final http.Response r;
    try {
      r = await http.Response.fromStream(await _client.send(req).timeout(const Duration(seconds: 10)));
    } on TimeoutException {
      throw const ApiException('O servidor demorou para responder.');
    } catch (_) {
      throw const ApiException('Não foi possível falar com o servidor.');
    }
    // 401 com token = sessão vencida; sem token (login) é senha errada e cai na mensagem da API.
    if (r.statusCode == 401 && _token != null) {
      sair();
      throw const SessaoExpiradaException();
    }
    if (r.statusCode >= 400) {
      throw ApiException(_mensagemDeErro(r) ?? 'Erro ${r.statusCode} no servidor.');
    }
    return r;
  }

  Future<dynamic> _json(String metodo, String caminho, [Object? corpo]) async {
    final r = await _enviar(metodo, caminho, corpo);
    return r.body.isEmpty ? null : jsonDecode(utf8.decode(r.bodyBytes));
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

  // ---- catálogo ----

  @override
  Future<List<Categoria>> categorias() async =>
      [for (final j in await _json('GET', '/api/categorias') as List) Categoria.fromJson(j)];

  @override
  Future<List<Servico>> servicos() async =>
      [for (final j in await _json('GET', '/api/servicos') as List) Servico.fromJson(j)];

  @override
  Future<List<Barbeiro>> barbeiros() async =>
      [for (final j in await _json('GET', '/api/barbeiros') as List) Barbeiro.fromJson(j)];

  // ---- conta ----

  @override
  Future<Usuario> login(String email, String senha) async {
    final j = await _json('POST', '/api/auth/login', {'email': email, 'senha': senha});
    _token = j['token'];
    return _usuario = Usuario.fromJson(j['usuario']);
  }

  @override
  void sair() {
    _token = null;
    _usuario = null;
  }

  @override
  Future<void> cadastrar({required String nome, required String email, required String telefone, required String senha}) =>
      _json('POST', '/api/auth/cadastro', {'nome': nome, 'email': email, 'telefone': telefone, 'senha': senha});

  @override
  Future<void> esqueciSenha(String email) => _json('POST', '/api/auth/esqueci-senha', {'email': email});

  @override
  Future<void> redefinirSenha({required String email, required String codigo, required String novaSenha}) =>
      _json('POST', '/api/auth/redefinir-senha', {'email': email, 'codigo': codigo, 'novaSenha': novaSenha});

  // ---- agendamentos ----

  // A API ainda não tem endpoint de horários ocupados: um horário tomado volta como 409 ao agendar.
  @override
  Future<Set<String>> horariosOcupados(int barbeiroId, DateTime dia) async => {};

  @override
  Future<List<Agendamento>> meusAgendamentos() async =>
      [for (final j in await _json('GET', '/api/agendamentos/meus') as List) Agendamento.fromJson(j)];

  // Nome e telefone do cliente vêm do login; a API exige os dois no corpo.
  Map<String, Object?> _corpo(int servicoId, int barbeiroId, DateTime dataHora) => {
        'servicoId': servicoId,
        'barbeiroId': barbeiroId,
        'dataHora': dataHora.toIso8601String(),
        'nomeCliente': _usuario?.nome,
        'telefoneCliente': _usuario?.telefone,
      };

  @override
  Future<Agendamento> criarAgendamento({required int servicoId, required int barbeiroId, required DateTime dataHora}) async =>
      Agendamento.fromJson(await _json('POST', '/api/agendamentos', _corpo(servicoId, barbeiroId, dataHora)));

  @override
  Future<Agendamento> alterarAgendamento(int id, {required int servicoId, required int barbeiroId, required DateTime dataHora}) async =>
      Agendamento.fromJson(await _json('PUT', '/api/agendamentos/$id', _corpo(servicoId, barbeiroId, dataHora)));

  // A API responde 204 ao cancelar; busca o agendamento para devolver o status novo.
  @override
  Future<Agendamento> cancelarAgendamento(int id) async {
    await _enviar('POST', '/api/agendamentos/$id/cancelar');
    return Agendamento.fromJson(await _json('GET', '/api/agendamentos/$id'));
  }
}
