import 'dart:convert';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:barbershop_app/data/http_repository.dart';
import 'package:barbershop_app/data/mock_repository.dart';
import 'package:barbershop_app/data/repository.dart';

http.Response _json(Object corpo, [int status = 200]) =>
    http.Response.bytes(utf8.encode(jsonEncode(corpo)), status, headers: {'content-type': 'application/json'});

HttpRepository _repo(MockClient cliente, [MockRepository? mock]) => HttpRepository(
    baseUrl: 'http://api.teste/', client: cliente, mock: (mock ?? MockRepository())..esperar = (_) => Duration.zero);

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

  test('agendamento de exemplo usa os ids do catálogo da API', () async {
    final repo = _repo(MockClient((req) async => switch (req.url.path) {
          '/api/servicos' => _json([
              {'id': 7, 'nome': 'Corte', 'categoriaId': 1, 'categoria': 'Cabelo', 'preco': 45.0, 'duracaoMinutos': 30},
            ]),
          '/api/barbeiros' => _json([{'id': 3, 'nome': 'Rafael Costa', 'iniciais': 'RC'}]),
          _ => http.Response('', 404),
        }));
    await repo.servicos();
    await repo.barbeiros();

    final ag = await repo.criarAgendamento(servicoId: 7, barbeiroId: 3, dataHora: DateTime(2030, 1, 1, 10));
    expect(ag.servico, 'Corte');
    expect(ag.barbeiro, 'Rafael Costa');
    expect(ag.valorTotal, 45.0);
  });

  test('erro do contrato vira ApiException com a mensagem', () async {
    final repo = _repo(MockClient((_) async => _json({'erro': 'Erro interno. Tente novamente.'}, 500)));
    expect(repo.servicos(), throwsA(isA<ApiException>().having((e) => e.mensagem, 'mensagem', 'Erro interno. Tente novamente.')));
  });

  test('servidor fora do ar vira ApiException', () async {
    final repo = _repo(MockClient((_) async => throw http.ClientException('sem rede')));
    expect(repo.barbeiros(), throwsA(isA<ApiException>()));
  });

  test('401 vira sessão expirada', () async {
    final repo = _repo(MockClient((_) async => http.Response('', 401)));
    expect(repo.categorias(), throwsA(isA<SessaoExpiradaException>()));
  });
}
