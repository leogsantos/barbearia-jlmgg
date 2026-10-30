import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'agendar_screens.dart';
import 'sessao.dart';

/// Abre o fluxo de agendamento já preenchido para trocar barbeiro, data e horário.
Future<void> editarAgendamento(BuildContext context, Agendamento a) async {
  try {
    final servicos = await app.repo.servicos();
    final servico = servicos.firstWhere((s) => s.id == a.servicoId);
    if (!context.mounted) return;
    Navigator.of(context).push(MaterialPageRoute(
        builder: (_) => BarbeiroScreen(AgendamentoDraft(servico: servico, editandoId: a.id))));
  } on StateError {
    if (context.mounted) mostrarErroSnack(context, 'Serviço indisponível', 'Esse serviço não está mais disponível para edição.');
  } catch (e) {
    if (context.mounted && !tratarSessaoExpirada(context, e)) {
      mostrarErroSnack(context, 'Não foi possível abrir', 'Tente de novo em instantes.');
    }
  }
}

/// Folha de confirmação (tela 13). Devolve true se o usuário confirmou.
Future<bool> confirmarCancelamento(BuildContext context, Agendamento a) async {
  final r = await showModalBottomSheet<bool>(
    context: context,
    builder: (sheet) => SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Container(
            width: 56, height: 56,
            decoration: BoxDecoration(color: Cores.erroFundo, shape: BoxShape.circle, border: Border.all(color: Cores.erro)),
            child: const Icon(Icons.warning_amber_rounded, color: Cores.erro, size: 28),
          ),
          const SizedBox(height: 16),
          Text('CANCELAR ESTE AGENDAMENTO?', textAlign: TextAlign.center, style: Estilos.titulo(28)),
          const SizedBox(height: 8),
          Text(
            '${a.servico}, ${a.dataHora.day.toString().padLeft(2, '0')}/${a.dataHora.month.toString().padLeft(2, '0')} às ${horaMinuto(a.dataHora)}, com ${a.barbeiro}. Você poderá marcar outro horário depois.',
            textAlign: TextAlign.center,
            style: Estilos.corpo(16, cor: Cores.textoSec),
          ),
          const SizedBox(height: 24),
          BotaoContorno('Cancelar agendamento', cor: Cores.erro, fundo: Cores.erroFundo, onPressed: () => Navigator.of(sheet).pop(true)),
          const SizedBox(height: 12),
          BotaoContorno('Voltar', onPressed: () => Navigator.of(sheet).pop(false)),
        ]),
      ),
    ),
  );
  return r == true;
}

class AgendamentoDetalheScreen extends StatefulWidget {
  final Agendamento agendamento;
  const AgendamentoDetalheScreen(this.agendamento, {super.key});

  @override
  State<AgendamentoDetalheScreen> createState() => _AgendamentoDetalheScreenState();
}

class _AgendamentoDetalheScreenState extends State<AgendamentoDetalheScreen> {
  late Agendamento _a = widget.agendamento;
  bool _alterou = false;
  bool _cancelando = false;

  bool get _podeAlterar => _a.confirmado && _a.dataHora.isAfter(DateTime.now());

  Future<void> _cancelar() async {
    if (!await confirmarCancelamento(context, _a)) return;
    setState(() => _cancelando = true);
    try {
      final novo = await app.repo.cancelarAgendamento(_a.id);
      if (mounted) {
        setState(() {
          _a = novo;
          _alterou = true;
        });
      }
    } on ApiException catch (e) {
      if (mounted) mostrarErroSnack(context, 'Não foi possível cancelar', e.mensagem);
    } catch (e) {
      if (mounted) tratarSessaoExpirada(context, e);
    } finally {
      if (mounted) setState(() => _cancelando = false);
    }
  }

  @override
  Widget build(BuildContext context) => PopScope(
        canPop: false,
        onPopInvokedWithResult: (didPop, _) {
          if (!didPop) Navigator.of(context).pop(_alterou);
        },
        child: Scaffold(
          appBar: AppBar(
            leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Voltar', onPressed: () => Navigator.of(context).pop(_alterou)),
            title: const Text('AGENDAMENTO'),
          ),
          body: ListView(padding: const EdgeInsets.all(16), children: [
            Align(alignment: Alignment.centerLeft, child: SeloStatus(_a.status)),
            const SizedBox(height: 16),
            Text(_a.servico.toUpperCase(), style: Estilos.titulo(44)),
            const SizedBox(height: 12),
            CartaoResumo([
              ('Data', diaSemanaCompleto(_a.dataHora)),
              ('Horário', horaMinuto(_a.dataHora)),
              ('Barbeiro', _a.barbeiro),
              ('Valor', formatarPreco(_a.valorTotal)),
            ], ultimoDestacado: true),
          ]),
          bottomNavigationBar: _podeAlterar
              ? SafeArea(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                      BotaoContorno('Editar agendamento', onPressed: () => editarAgendamento(context, _a)),
                      const SizedBox(height: 12),
                      BotaoContorno('Cancelar agendamento', cor: Cores.erro, fundo: Cores.erroFundo, onPressed: _cancelando ? null : _cancelar),
                    ]),
                  ),
                )
              : null,
        ),
      );
}
