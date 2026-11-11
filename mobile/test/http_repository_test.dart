import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:barbershop_app/data/http_repository.dart';
import 'package:barbershop_app/data/repository.dart';

http.Response _json(Object corpo, [int status = 200]) =>
    http.Response.bytes(utf8.encode(jsonEncode(corpo)), status, headers: {'content-type': 'application/json'});

HttpRepository _repo(MockClient cliente) => HttpRepository(baseUrl: 'http://api.teste/', client: cliente);

const _login = {
  'token': 'abc.def.ghi',
  'expiraEm': '2030-01-01T10:00:00',
  'usuario': {'usuarioId': 3, 'nome': 'Ana', 'email': 'ana@exemplo.com', 'tipoUsuario': 'Cliente', 'telefone': '11999990000'},
};

const _agendamento = {
  'agendamentoId': 10, 'usuarioId': 3, 'servicoId': 7, 'servico': 'Corte', 'barbeiroId': 3, 'barbeiro': 'Rafael Costa',
  'dataHora': '2030-01-01T10:00:00', 'status': 'Confirmado', 'valorTotal': 45.0,
  'nomeCliente': 'Ana', 'telefoneCliente': '11999990000', 'observacoes': null,
};

void main() {
  test('catálogo vem da API no formato do contrato', () async {
    final repo = _repo(MockClient((req) async {
      expect(req.url.toString(), startsWith('http://api.teste/api/'));
      return switch (req.url.path) {
        '/api/categorias' => _json([{'id': 1, 'nome': 'Cabelo', 'icone': 'ti-scissors'}, {'id': 2, 'nome': 'Barba', 'icone': null}]),
        '/api/servicos' => _json([
            {'id': 7, 'nome': 'Corte', 'categoriaId': 1, 'categoria': 'Cabelo', 'preco': 45.0, 'duracaoMinutos': 30},
            {'id': 8, 'nome': 'Barba completa', 'categoriaId': 2, 'categoria': 'Barba', 'preco': null, 'duracaoMinutos': 30},
          ]),
        '/api/barbeiros' => _json([{'id': 3, 'nome': 'Rafael Costa', 'iniciais': 'RC'}]),
        _ => http.Response('', 404),
      };
    }));

    final cats = await repo.categorias();
    expect(cats.map((c) => c.nome), ['Cabelo', 'Barba']);
    expect(cats[1].icone, isNull);

    final servicos = await repo.servicos();
    expect(servicos.first.preco, 45.0);
    expect(servicos.last.preco, isNull); // "A consultar"

    final barbeiros = await repo.barbeiros();
    expect(barbeiros.single.iniciais, 'RC');
  });

  test('login guarda o token e as chamadas seguintes mandam Authorization', () async {
    final auth = <String?>[];
    final repo = _repo(MockClient((req) async {
      auth.add(req.headers['Authorization']);
      return req.url.path == '/api/auth/login' ? _json(_login) : _json([_agendamento]);
    }));

    final u = await repo.login('ana@exemplo.com', 'segredo123');
    expect((u.id, u.nome, u.tipo, u.telefone), (3, 'Ana', 'Cliente', '11999990000'));

    final lista = await repo.meusAgendamentos();
    expect(lista.single.id, 10);
    expect(auth, [null, 'Bearer abc.def.ghi']);
  });

  test('senha errada no login mostra a mensagem da API, não sessão expirada', () async {
    final repo = _repo(MockClient((_) async => _json({'erro': 'E-mail ou senha inválidos.'}, 401)));
    expect(repo.login('a@b.c', 'x'),
        throwsA(isA<ApiException>().having((e) => e.mensagem, 'mensagem', 'E-mail ou senha inválidos.')));
  });

  test('401 depois do login vira sessão expirada e esquece o token', () async {
    final auth = <String?>[];
    var vencido = true;
    final repo = _repo(MockClient((req) async {
      if (req.url.path == '/api/auth/login') return _json(_login);
      auth.add(req.headers['Authorization']);
      return vencido ? http.Response('', 401) : _json([]);
    }));
    await repo.login('ana@exemplo.com', 'segredo123');
    await expectLater(repo.meusAgendamentos(), throwsA(isA<SessaoExpiradaException>()));

    vencido = false;
    await repo.meusAgendamentos();
    expect(auth, ['Bearer abc.def.ghi', null]);
  });

  test('criar agendamento manda nome e telefone do login e a data sem fuso', () async {
    late Map<String, dynamic> enviado;
    final repo = _repo(MockClient((req) async {
      if (req.url.path == '/api/auth/login') return _json(_login);
      expect(req.method, 'POST');
      expect(req.url.path, '/api/agendamentos');
      enviado = jsonDecode(req.body);
      return _json(_agendamento, 201);
    }));
    await repo.login('ana@exemplo.com', 'segredo123');

    final ag = await repo.criarAgendamento(servicoId: 7, barbeiroId: 3, dataHora: DateTime(2030, 1, 1, 10));
    expect(enviado['nomeCliente'], 'Ana');
    expect(enviado['telefoneCliente'], '11999990000');
    expect(enviado['dataHora'], startsWith('2030-01-01T10:00:00'));
    expect(enviado['dataHora'], isNot(contains('Z')));
    expect((ag.id, ag.servico, ag.valorTotal), (10, 'Corte', 45.0));
  });

  test('horário ocupado volta como ApiException (409)', () async {
    final repo = _repo(MockClient((_) async => _json({'erro': 'Horário indisponível'}, 409)));
    expect(repo.criarAgendamento(servicoId: 7, barbeiroId: 3, dataHora: DateTime(2030, 1, 1, 10)),
        throwsA(isA<ApiException>().having((e) => e.mensagem, 'mensagem', 'Horário indisponível')));
  });

  test('cancelar chama POST (204) e depois busca o agendamento com o status novo', () async {
    final chamadas = <String>[];
    final repo = _repo(MockClient((req) async {
      chamadas.add('${req.method} ${req.url.path}');
      return req.method == 'POST' ? http.Response('', 204) : _json({..._agendamento, 'status': 'Cancelado'});
    }));
    final ag = await repo.cancelarAgendamento(10);
    expect(chamadas, ['POST /api/agendamentos/10/cancelar', 'GET /api/agendamentos/10']);
    expect(ag.status, 'Cancelado');
  });

  test('cadastro e recuperação de senha usam os endpoints de /api/auth', () async {
    final chamadas = <String>[];
    final corpos = <String>[];
    final repo = _repo(MockClient((req) async {
      chamadas.add('${req.method} ${req.url.path}');
      corpos.add(req.body);
      return _json({'mensagem': 'ok'});
    }));
    await repo.cadastrar(nome: 'Ana', email: 'a@b.c', telefone: '11999990000', senha: 'segredo123');
    await repo.esqueciSenha('a@b.c');
    await repo.redefinirSenha(email: 'a@b.c', codigo: '123456', novaSenha: 'outrasenha1');
    expect(chamadas, ['POST /api/auth/cadastro', 'POST /api/auth/esqueci-senha', 'POST /api/auth/redefinir-senha']);
    expect(corpos.last, contains('"novaSenha":"outrasenha1"'));
  });

  test('erro do contrato vira ApiException com a mensagem', () async {
    final repo = _repo(MockClient((_) async => _json({'erro': 'Erro interno. Tente novamente.'}, 500)));
    expect(repo.servicos(),
        throwsA(isA<ApiException>().having((e) => e.mensagem, 'mensagem', 'Erro interno. Tente novamente.')));
  });

  test('servidor fora do ar vira ApiException', () async {
    final repo = _repo(MockClient((_) async => throw http.ClientException('sem rede')));
    expect(repo.barbeiros(), throwsA(isA<ApiException>()));
  });
}
