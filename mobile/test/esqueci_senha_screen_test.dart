import 'dart:async';

import 'package:barbershop_app/data/mock_repository.dart';
import 'package:barbershop_app/data/repository.dart';
import 'package:barbershop_app/screens/esqueci_senha_screen.dart';
import 'package:barbershop_app/theme.dart';
import 'package:barbershop_app/widgets/code_input.dart';
import 'package:barbershop_app/widgets/common.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  setUpAll(() async {
    // As fontes reais evitam que a fonte Ahem altere a largura dos textos da tela.
    for (final (familia, arquivo) in [
      ('Bebas Neue', 'assets/fonts/BebasNeue-Regular.ttf'),
      ('DM Sans', 'assets/fonts/DMSans-Variable.ttf'),
    ]) {
      final loader = FontLoader(familia)..addFont(rootBundle.load(arquivo));
      await loader.load();
    }
  });

  testWidgets('pedido e reenvio mantêm mensagem genérica sem prometer um novo e-mail', (tester) async {
    final repo = _RecoveryRepository();
    await _abrir(tester, repo);
    await _enviar(tester, 'ausente@tests.example');

    expect(repo.pedidos, ['ausente@tests.example']);
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
    _expectMensagemGenerica(tester);
    expect(find.text('Verificar código'), findsNothing);
    expect(_continuar(tester).onPressed, isNull);

    await _tocar(tester, find.text('Reenviar código'));

    expect(repo.pedidos, ['ausente@tests.example', 'ausente@tests.example']);
    _expectMensagemGenerica(tester);
    expect(find.text('Enviamos um novo código.'), findsNothing);
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
  });

  testWidgets('qualquer código de seis dígitos só continua; a confirmação é feita ao salvar', (tester) async {
    final repo = _RecoveryRepository();
    String? resultado;
    await _abrir(tester, repo, onResult: (value) => resultado = value);
    await _enviar(tester);
    await _informarCodigo(tester, '049572');

    expect(repo.redefinicoes, isEmpty);
    await _tocar(tester, find.text('Continuar'));
    expect(find.text('NOVA SENHA'), findsOneWidget);
    expect(repo.redefinicoes, isEmpty);
    await _informarSenha(tester);
    await _tocar(tester, find.text('Salvar nova senha'));

    expect(repo.redefinicoes, [(email: 'cliente@tests.example', codigo: '049572', novaSenha: 'SenhaNova123!')]);
    expect(resultado, 'Senha alterada. Entre com a nova senha.');
    expect(find.byType(EsqueciSenhaScreen), findsNothing);
  });

  testWidgets('alterar e-mail descarta código e senhas antes de recuperar outra conta', (tester) async {
    final repo = _RecoveryRepository();
    await _abrir(tester, repo);
    await _enviar(tester);
    await _informarCodigo(tester, '837291');
    await _tocar(tester, find.text('Continuar'));
    await _informarSenha(tester, 'SenhaAnterior123!');

    await _tocar(tester, find.text('Alterar e-mail'));
    expect(find.text('SEU E-MAIL'), findsOneWidget);
    expect(repo.redefinicoes, isEmpty);
    await _enviar(tester, 'corrigido@tests.example');
    expect(repo.pedidos, ['cliente@tests.example', 'corrigido@tests.example']);
    expect(_codigo(tester).controller!.text, isEmpty);
    expect(_continuar(tester).onPressed, isNull);

    await _informarCodigo(tester, '492837');
    await _tocar(tester, find.text('Continuar'));
    expect(_campo(tester, 'Nova senha').controller!.text, isEmpty);
    expect(_campo(tester, 'Confirmar nova senha').controller!.text, isEmpty);
    await _informarSenha(tester);
    await _tocar(tester, find.text('Salvar nova senha'));
    expect(repo.redefinicoes.single.email, 'corrigido@tests.example');
    expect(repo.redefinicoes.single.codigo, '492837');
  });

  testWidgets('voltar da nova senha limpa também o código invisível e o reenvio limpa as caixas', (tester) async {
    final repo = _RecoveryRepository();
    await _abrir(tester, repo);
    await _enviar(tester);
    await _informarCodigo(tester, '837291');
    await _tocar(tester, find.text('Continuar'));
    await _informarSenha(tester);

    await _tocar(tester, find.byTooltip('Voltar'));
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
    expect(_codigo(tester).controller!.text, isEmpty);
    expect(_continuar(tester).onPressed, isNull);

    await _informarCodigo(tester, '492837');
    await _tocar(tester, find.text('Reenviar código'));
    expect(repo.pedidos.length, 2);
    expect(_codigo(tester).controller!.text, isEmpty);
    expect(_continuar(tester).onPressed, isNull);
    expect(repo.redefinicoes, isEmpty);
  });

  testWidgets('envio pendente bloqueia o e-mail e as duas formas de voltar', (tester) async {
    final pending = Completer<void>();
    final repo = _RecoveryRepository()..aoSolicitar = () => pending.future;
    await _abrir(tester, repo);
    await tester.enterText(_campoFinder('E-mail'), 'cliente@tests.example');
    final campoEmail = _campo(tester, 'E-mail').controller!;
    await _tocarSemEsperar(tester, find.text('Enviar código'));

    expect(repo.pedidos, ['cliente@tests.example']);
    expect(_campo(tester, 'E-mail').enabled, isFalse);
    expect(_botaoVoltar(tester).onPressed, isNull);
    expect(tester.widget<PopScope>(find.byWidgetPredicate((widget) => widget is PopScope)).canPop, isFalse);
    // Mesmo uma alteração programática/autofill não muda o destinatário capturado.
    campoEmail.text = 'outro@tests.example';
    await tester.binding.handlePopRoute();
    await tester.pump();
    expect(find.byType(EsqueciSenhaScreen), findsOneWidget);

    pending.complete();
    await tester.pumpAndSettle();
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
    expect(find.text('cliente@tests.example'), findsOneWidget);
    expect(find.text('outro@tests.example'), findsNothing);
    expect(repo.pedidos.length, 1);
    expect(_botaoVoltar(tester).onPressed, isNotNull);
  });

  testWidgets('reenvio pendente bloqueia digitação, continuar, troca de e-mail e retorno', (tester) async {
    final repo = _RecoveryRepository();
    await _abrir(tester, repo);
    await _enviar(tester);
    await _informarCodigo(tester, '837291');
    final pending = Completer<void>();
    repo.aoSolicitar = () => pending.future;
    await _tocarSemEsperar(tester, find.text('Reenviar código'));

    expect(_codigo(tester).enabled, isFalse);
    expect(_continuar(tester).onPressed, isNull);
    expect(_outlined(tester, 'Reenviar código').onPressed, isNull);
    expect(_alterarEmail(tester).onPressed, isNull);
    expect(_botaoVoltar(tester).onPressed, isNull);
    expect(repo.pedidos.length, 2);
    expect(repo.redefinicoes, isEmpty);

    pending.complete();
    await tester.pumpAndSettle();
    expect(_codigo(tester).enabled, isTrue);
    expect(_codigo(tester).controller!.text, isEmpty);
    expect(_continuar(tester).onPressed, isNull);
    expect(_alterarEmail(tester).onPressed, isNotNull);
  });

  testWidgets('falha no envio mantém a tela editável sem afirmar envio ou sucesso', (tester) async {
    final repo = _RecoveryRepository()
      ..aoSolicitar = () async => throw const ApiException('Não foi possível falar com o servidor.');
    String? resultado;
    await _abrir(tester, repo, onResult: (value) => resultado = value);
    await _enviar(tester);

    expect(find.text('SEU E-MAIL'), findsOneWidget);
    expect(find.text('Não foi possível falar com o servidor.'), findsOneWidget);
    expect(_campo(tester, 'E-mail').enabled, isTrue);
    expect(_botaoVoltar(tester).onPressed, isNotNull);
    expect(resultado, isNull);
    expect(repo.redefinicoes, isEmpty);
    repo.aoSolicitar = null;
    await _enviar(tester, 'corrigido@tests.example');
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
    expect(find.text('Não foi possível falar com o servidor.'), findsNothing);
  });

  testWidgets('erro de código limpa as caixas e libera nova tentativa sem concluir a troca', (tester) async {
    final repo = _RecoveryRepository()
      ..aoRedefinir = () async => throw const ApiException('Código inválido ou expirado. Solicite um novo código.');
    String? resultado;
    await _abrir(tester, repo, onResult: (value) => resultado = value);
    await _enviar(tester);
    await _informarCodigo(tester, '837291');
    await _tocar(tester, find.text('Continuar'));
    await _informarSenha(tester);
    await _tocar(tester, find.text('Salvar nova senha'));

    expect(resultado, isNull);
    expect(find.text('DIGITE O CÓDIGO'), findsOneWidget);
    expect(find.text('Código inválido ou expirado. Solicite um novo código.'), findsOneWidget);
    expect(_codigo(tester).controller!.text, isEmpty);
    expect(_continuar(tester).onPressed, isNull);
    expect(_outlined(tester, 'Reenviar código').onPressed, isNotNull);
    expect(_alterarEmail(tester).onPressed, isNotNull);
    repo.aoRedefinir = null;
    await _informarCodigo(tester, '492837');
    await _tocar(tester, find.text('Continuar'));
    expect(find.text('NOVA SENHA'), findsOneWidget);
    expect(find.text('Código inválido ou expirado. Solicite um novo código.'), findsNothing);
    expect(repo.redefinicoes.length, 1);
  });

  testWidgets('salvamento pendente não permite editar credenciais nem sair e só conclui após resposta', (tester) async {
    final pending = Completer<void>();
    final repo = _RecoveryRepository()..aoRedefinir = () => pending.future;
    String? resultado;
    await _abrir(tester, repo, onResult: (value) => resultado = value);
    await _enviar(tester);
    await _informarCodigo(tester, '837291');
    await _tocar(tester, find.text('Continuar'));
    await _informarSenha(tester);
    await _tocarSemEsperar(tester, find.text('Salvar nova senha'));

    expect(_campo(tester, 'Nova senha').enabled, isFalse);
    expect(_campo(tester, 'Confirmar nova senha').enabled, isFalse);
    expect(_botaoVoltar(tester).onPressed, isNull);
    expect(_alterarEmail(tester).onPressed, isNull);
    expect(resultado, isNull);
    expect(repo.redefinicoes.length, 1);
    await tester.binding.handlePopRoute();
    await tester.pump();
    expect(find.byType(EsqueciSenhaScreen), findsOneWidget);

    pending.complete();
    await tester.pumpAndSettle();
    expect(resultado, 'Senha alterada. Entre com a nova senha.');
    expect(find.byType(EsqueciSenhaScreen), findsNothing);
  });

  for (final tamanho in [const Size(390, 844), const Size(320, 568)]) {
    testWidgets(
      'recuperação mantém controles alcançáveis sem overflow em ${tamanho.width.toInt()}x${tamanho.height.toInt()}',
      (tester) async {
        final repo = _RecoveryRepository();
        const email =
            'cliente.com.nome.e.sobrenome.extensos+recuperacao.de.acesso@atendimento.barbearia-exemplo.com.br';
        await _abrir(tester, repo, tamanho: tamanho);
        expect(tester.takeException(), isNull);

        await tester.enterText(_campoFinder('E-mail'), email);
        await _controleAlcancavel(tester, find.text('Enviar código'));
        await _tocar(tester, find.text('Enviar código'));
        expect(find.text(email), findsOneWidget);
        expect(tester.takeException(), isNull);
        await _controleAlcancavel(tester, find.text('Alterar e-mail'));
        await _controleAlcancavel(tester, find.text('Continuar'));

        await _informarCodigo(tester, '837291');
        await _tocar(tester, find.text('Continuar'));
        expect(find.text('NOVA SENHA'), findsOneWidget);
        expect(tester.takeException(), isNull);
        await _informarSenha(tester);
        await _controleAlcancavel(tester, find.text('Salvar nova senha'));
        await _controleAlcancavel(tester, find.text('Alterar e-mail'));

        await _tocar(tester, find.text('Alterar e-mail'));
        expect(find.text('SEU E-MAIL'), findsOneWidget);
        await _controleAlcancavel(tester, find.text('Enviar código'));
        expect(repo.redefinicoes, isEmpty);
        expect(tester.takeException(), isNull);
      },
    );
  }
}

// Nada é enviado à rede: cada teste escolhe quando o pedido termina ou falha.
class _RecoveryRepository extends MockRepository {
  final pedidos = <String>[];
  final redefinicoes = <({String email, String codigo, String novaSenha})>[];
  Future<void> Function()? aoSolicitar;
  Future<void> Function()? aoRedefinir;

  @override
  Future<void> esqueciSenha(String email) async {
    pedidos.add(email);
    await aoSolicitar?.call();
  }

  @override
  Future<void> redefinirSenha({required String email, required String codigo, required String novaSenha}) async {
    redefinicoes.add((email: email, codigo: codigo, novaSenha: novaSenha));
    await aoRedefinir?.call();
  }
}

Future<void> _abrir(
  WidgetTester tester,
  _RecoveryRepository repo, {
  ValueChanged<String?>? onResult,
  Size tamanho = const Size(430, 1100),
}) async {
  await tester.binding.setSurfaceSize(tamanho);
  addTearDown(() => tester.binding.setSurfaceSize(null));
  await tester.pumpWidget(
    MaterialApp(
      theme: temaApp(),
      home: Builder(
        builder: (context) => Scaffold(
          body: Center(
            child: FilledButton(
              onPressed: () async {
                final resultado = await Navigator.of(context)
                    .push<String>(MaterialPageRoute(builder: (_) => EsqueciSenhaScreen(repository: repo)));
                onResult?.call(resultado);
              },
              child: const Text('Abrir recuperação'),
            ),
          ),
        ),
      ),
    ),
  );
  await _tocar(tester, find.text('Abrir recuperação'));
}

Finder _campoFinder(String rotulo) => find.descendant(
  of: find.byWidgetPredicate((widget) => widget is CampoTexto && widget.rotulo == rotulo),
  matching: find.byType(TextField),
);

TextField _campo(WidgetTester tester, String rotulo) => tester.widget<TextField>(_campoFinder(rotulo));
Finder get _codigoFinder => find.descendant(of: find.byType(CodigoInput), matching: find.byType(TextField));
TextField _codigo(WidgetTester tester) => tester.widget<TextField>(_codigoFinder);
IconButton _botaoVoltar(WidgetTester tester) =>
    tester.widget<IconButton>(find.byWidgetPredicate((widget) => widget is IconButton && widget.tooltip == 'Voltar'));
FilledButton _continuar(WidgetTester tester) =>
    tester.widget<FilledButton>(find.widgetWithText(FilledButton, 'Continuar'));
OutlinedButton _outlined(WidgetTester tester, String texto) =>
    tester.widget<OutlinedButton>(find.widgetWithText(OutlinedButton, texto));

ButtonStyleButton _alterarEmail(WidgetTester tester) => tester.widget<ButtonStyleButton>(
  find
      .ancestor(
        of: find.text('Alterar e-mail'),
        matching: find.byWidgetPredicate((widget) => widget is ButtonStyleButton),
      )
      .first,
);

Future<void> _tocar(WidgetTester tester, Finder finder) async {
  await tester.pump();
  await tester.ensureVisible(finder);
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

Future<void> _controleAlcancavel(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder);
  await tester.pumpAndSettle();
  expect(finder.hitTestable(), findsOneWidget);
  expect(tester.takeException(), isNull);
}

Future<void> _tocarSemEsperar(WidgetTester tester, Finder finder) async {
  await tester.pump();
  await tester.ensureVisible(finder);
  await tester.tap(finder);
  await tester.pump();
}

Future<void> _enviar(WidgetTester tester, [String email = 'cliente@tests.example']) async {
  await tester.enterText(_campoFinder('E-mail'), email);
  await _tocar(tester, find.text('Enviar código'));
}

Future<void> _informarCodigo(WidgetTester tester, String codigo) async {
  await tester.enterText(_codigoFinder, codigo);
  await tester.pump();
}

Future<void> _informarSenha(WidgetTester tester, [String senha = 'SenhaNova123!']) async {
  await tester.enterText(_campoFinder('Nova senha'), senha);
  await tester.enterText(_campoFinder('Confirmar nova senha'), senha);
  await tester.pump();
}

void _expectMensagemGenerica(WidgetTester tester) {
  final avisos = tester.widgetList<Aviso>(find.byType(Aviso)).map((aviso) => aviso.texto.toLowerCase());
  expect(avisos.any((texto) => texto.startsWith('se ')), isTrue);
  expect(find.text('Enviamos um novo código.'), findsNothing);
}
