import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:barbershop_app/app_state.dart';
import 'package:barbershop_app/data/mock_repository.dart';
import 'package:barbershop_app/main.dart';
import 'package:barbershop_app/screens/agendamentos_screen.dart';

void main() {
  setUpAll(() async {
    await initializeDateFormatting('pt_BR');
    // flutter test usa a fonte Ahem; carrega as fontes do app para o layout ser o real.
    for (final (familia, arquivo) in [
      ('Bebas Neue', 'assets/fonts/BebasNeue-Regular.ttf'),
      ('DM Sans', 'assets/fonts/DMSans-Variable.ttf'),
    ]) {
      final loader = FontLoader(familia)..addFont(rootBundle.load(arquivo));
      await loader.load();
    }
  });

  testWidgets('splash leva ao login; login leva às telas principais', (tester) async {
    (app.repo as MockRepository).esperar = (_) => Duration.zero;
    await tester.binding.setSurfaceSize(const Size(390, 844));
    await tester.pumpWidget(const BarbershopApp());
    expect(find.text('BARBEARIA JLMGG'), findsOneWidget);

    await tester.pump(const Duration(milliseconds: 1600));
    await tester.pumpAndSettle();
    expect(find.text('ENTRAR'), findsOneWidget);

    await tester.enterText(find.byType(TextField).at(0), 'carlos.mendes@email.com');
    await tester.enterText(find.byType(TextField).at(1), 'senha1234');
    await tester.tap(find.widgetWithText(FilledButton, 'Entrar'));
    await tester.pumpAndSettle();

    expect(find.text('SERVIÇOS'), findsWidgets);
    expect(find.text('Degradê'), findsOneWidget);
    expect(find.text('R\$ 45'), findsOneWidget);
    expect(find.text('A consultar'), findsOneWidget);
  });

  testWidgets('voltar do cadastro com sucesso limpa o erro do login', (tester) async {
    (app.repo as MockRepository).esperar = (_) => Duration.zero;
    await tester.binding.setSurfaceSize(const Size(390, 1100));
    await tester.pumpWidget(const BarbershopApp());
    await tester.pump(const Duration(milliseconds: 1600));
    await tester.pumpAndSettle();

    await tester.tap(find.widgetWithText(FilledButton, 'Entrar'));
    await tester.pump();
    expect(find.text('Informe seu e-mail.'), findsOneWidget);

    await tester.tap(find.text('Criar conta'));
    await tester.pumpAndSettle();
    final dados = ['Ana Souza', 'ana@email.com', '11900000000', 'senha1234', 'senha1234'];
    for (final (i, valor) in dados.indexed) {
      await tester.enterText(find.byType(TextField).at(i), valor);
    }
    await tester.tap(find.widgetWithText(FilledButton, 'Criar conta'));
    await tester.pumpAndSettle();

    expect(find.text('Conta criada. Entre para continuar.'), findsOneWidget);
    expect(find.text('Informe seu e-mail.'), findsNothing);
    expect(find.text('Confira sua senha'), findsNothing);
  });

  testWidgets('agendar: serviço, barbeiro, data, horário e confirmação', (tester) async {
    (app.repo as MockRepository).esperar = (_) => Duration.zero;
    await tester.binding.setSurfaceSize(const Size(390, 1100));
    await tester.pumpWidget(const BarbershopApp());
    await tester.pump(const Duration(milliseconds: 1600));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField).at(0), 'a@b.com');
    await tester.enterText(find.byType(TextField).at(1), 'senha1234');
    await tester.tap(find.widgetWithText(FilledButton, 'Entrar'));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Degradê'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Agendar este serviço'));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Rafael Costa'));
    await tester.pump();
    await tester.tap(find.text('Continuar'));
    await tester.pumpAndSettle();

    // último dia do mês corrente pode já ter passado; usa o mês seguinte
    await tester.tap(find.byTooltip('Próximo mês'));
    await tester.pump();
    await tester.tap(find.text('15'));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.text('14:00'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('14:00'));
    await tester.pump();
    await tester.tap(find.text('Continuar'));
    await tester.pumpAndSettle();

    expect(find.text('CONFIRA OS DADOS'), findsOneWidget);
    await tester.tap(find.text('Confirmar agendamento'));
    await tester.pumpAndSettle();
    expect(find.textContaining('CONFIRMADO'), findsOneWidget);

    await tester.tap(find.text('Ver meus agendamentos'));
    await tester.pumpAndSettle();
    expect(find.text('AGENDAMENTOS'), findsWidgets);
    expect(find.text('Degradê'), findsWidgets);
  });

  testWidgets('lista de agendamentos recarrega quando a aba volta a ser aberta', (tester) async {
    final repo = app.repo as MockRepository..esperar = (_) => Duration.zero;
    await tester.binding.setSurfaceSize(const Size(390, 844));
    final ativa = ValueNotifier(false);
    await tester.pumpWidget(MaterialApp(
      home: ValueListenableBuilder<bool>(
          valueListenable: ativa, builder: (_, v, _) => AgendamentosScreen(ativa: v, onAgendar: () {})),
    ));
    await tester.pumpAndSettle();

    // Agendamento feito em outro lugar (site): só existe no servidor.
    // runAsync: o repositório de exemplo usa Future.delayed, que o relógio falso do teste não avança.
    final nome = (await tester.runAsync(() async {
      final servico = (await repo.servicos()).first;
      final barbeiro = (await repo.barbeiros()).first;
      await repo.criarAgendamento(
          servicoId: servico.id, barbeiroId: barbeiro.id, dataHora: DateTime.now().add(const Duration(days: 1))); // antes dos de exemplo: aparece no topo da lista
      return servico.nome;
    }))!;
    final antes = find.text(nome).evaluate().length;

    ativa.value = true;
    await tester.pump(); // reconstrói e dispara o recarregamento
    await tester.pump(const Duration(milliseconds: 50)); // deixa a resposta chegar
    await tester.pumpAndSettle();
    expect(find.text(nome).evaluate().length, greaterThan(antes));
  });
}
