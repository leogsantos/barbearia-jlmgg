import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'agendamento_detalhe_screen.dart';
import 'sessao.dart';

class AgendamentosScreen extends StatefulWidget {
  /// Leva para a aba de serviços (botão da lista vazia).
  final VoidCallback onAgendar;

  /// A aba está visível. A tela fica viva na barra inferior, então recarrega quando volta a ser a aba aberta.
  final bool ativa;
  const AgendamentosScreen({super.key, required this.onAgendar, this.ativa = true});

  @override
  State<AgendamentosScreen> createState() => _AgendamentosScreenState();
}

class _AgendamentosScreenState extends State<AgendamentosScreen> with WidgetsBindingObserver {
  List<Agendamento>? _lista;
  bool _erro = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _carregar();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  // Agendamentos feitos em outro lugar (site) aparecem ao abrir a aba ou ao voltar para o app.
  @override
  void didUpdateWidget(AgendamentosScreen antigo) {
    super.didUpdateWidget(antigo);
    if (widget.ativa && !antigo.ativa) _carregar();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState estado) {
    if (estado == AppLifecycleState.resumed && widget.ativa) _carregar();
  }

  Future<void> _carregar() async {
    try {
      final l = await app.repo.meusAgendamentos();
      if (mounted) {
        setState(() {
          _lista = l;
          _erro = false;
        });
      }
    } catch (e) {
      if (!mounted || tratarSessaoExpirada(context, e)) return;
      if (_lista == null) {
        setState(() => _erro = true);
      } else {
        mostrarErroSnack(context, 'Não foi possível atualizar', 'Mostrando os dados da última sincronização.');
      }
    }
  }

  Future<void> _abrir(Agendamento a) async {
    final mudou = await Navigator.of(context)
        .push<bool>(MaterialPageRoute(builder: (_) => AgendamentoDetalheScreen(a)));
    if (mudou == true) _carregar();
  }

  Future<void> _cancelar(Agendamento a) async {
    if (!await confirmarCancelamento(context, a)) return;
    try {
      await app.repo.cancelarAgendamento(a.id);
      await _carregar();
    } on ApiException catch (e) {
      if (mounted) mostrarErroSnack(context, 'Não foi possível cancelar', e.mensagem);
    } catch (e) {
      if (mounted) tratarSessaoExpirada(context, e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final agora = DateTime.now();
    final proximos = (_lista ?? []).where((a) => a.confirmado && a.dataHora.isAfter(agora)).toList()
      ..sort((a, b) => a.dataHora.compareTo(b.dataHora));
    final historico = (_lista ?? []).where((a) => !(a.confirmado && a.dataHora.isAfter(agora))).toList()
      ..sort((a, b) => b.dataHora.compareTo(a.dataHora));

    return DefaultTabController(
      length: 2,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('AGENDAMENTOS'),
          // No navegador do PC não dá para "puxar" a lista; o botão faz o mesmo.
          actions: [IconButton(icon: const Icon(Icons.refresh), tooltip: 'Atualizar', onPressed: _carregar)],
          bottom: TabBar(
            indicatorColor: Cores.dourado,
            labelColor: Cores.dourado,
            unselectedLabelColor: Cores.textoSec,
            labelStyle: Estilos.corpo(14, peso: FontWeight.w500),
            dividerColor: Cores.borda,
            tabs: const [Tab(text: 'Próximos'), Tab(text: 'Histórico')],
          ),
        ),
        body: _erro
            ? EstadoTela(
                icone: Icons.wifi_off, cor: Cores.erro, fundo: Cores.erroFundo,
                titulo: 'Não conseguimos falar com o servidor',
                mensagem: 'Confira sua internet e tente de novo.',
                acao: 'Tentar de novo',
                onAcao: () {
                  setState(() => _erro = false);
                  _carregar();
                })
            : _lista == null
                ? const Carregando()
                : TabBarView(children: [
                    _Lista(proximos, vazio: true, onRefresh: _carregar, onAbrir: _abrir, onCancelar: _cancelar, onAgendar: widget.onAgendar),
                    _Lista(historico, vazio: false, onRefresh: _carregar, onAbrir: _abrir, onCancelar: _cancelar, onAgendar: widget.onAgendar),
                  ]),
      ),
    );
  }
}

class _Lista extends StatelessWidget {
  final List<Agendamento> itens;
  final bool vazio; // true = aba "Próximos"
  final Future<void> Function() onRefresh;
  final ValueChanged<Agendamento> onAbrir;
  final ValueChanged<Agendamento> onCancelar;
  final VoidCallback onAgendar;
  const _Lista(this.itens,
      {required this.vazio, required this.onRefresh, required this.onAbrir, required this.onCancelar, required this.onAgendar});

  @override
  Widget build(BuildContext context) => RefreshIndicator(
        color: Cores.dourado,
        backgroundColor: Cores.elevada,
        onRefresh: onRefresh,
        child: itens.isEmpty
            ? LayoutBuilder(
                builder: (_, c) => SingleChildScrollView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  child: SizedBox(
                    height: c.maxHeight,
                    child: EstadoTela(
                      icone: Icons.event_busy_outlined,
                      titulo: vazio ? 'Nenhum agendamento próximo' : 'Nada por aqui ainda',
                      mensagem: vazio
                          ? 'Que tal marcar um horário? É rápido.'
                          : 'Seus agendamentos concluídos e cancelados aparecem aqui.',
                      acao: vazio ? 'Agendar horário' : null,
                      onAcao: onAgendar,
                    ),
                  ),
                ),
              )
            : ListView(
                physics: const AlwaysScrollableScrollPhysics(),
                padding: const EdgeInsets.all(16),
                children: [
                  for (final a in itens)
                    _CartaoAgendamento(a,
                        acoes: vazio, onAbrir: () => onAbrir(a), onEditar: () => editarAgendamento(context, a), onCancelar: () => onCancelar(a)),
                ],
              ),
      );
}

class _CartaoAgendamento extends StatelessWidget {
  final Agendamento a;
  final bool acoes;
  final VoidCallback onAbrir;
  final VoidCallback onEditar;
  final VoidCallback onCancelar;
  const _CartaoAgendamento(this.a, {required this.acoes, required this.onAbrir, required this.onEditar, required this.onCancelar});

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: Material(
          color: Cores.superficie,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: const BorderSide(color: Cores.borda)),
          child: InkWell(
            borderRadius: BorderRadius.circular(12),
            onTap: onAbrir,
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Container(
                    width: 64, height: 72,
                    decoration: BoxDecoration(color: Cores.elevada, borderRadius: BorderRadius.circular(8)),
                    child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                      Text('${a.dataHora.day}', style: Estilos.titulo(32)),
                      Text(DateFormat('MMM', 'pt_BR').format(a.dataHora).replaceAll('.', '').toUpperCase(),
                          style: Estilos.corpo(12, cor: Cores.textoSec)),
                    ]),
                  ),
                  const SizedBox(width: 16),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(a.servico, style: Estilos.corpo(16, peso: FontWeight.w600)),
                      Text('com ${a.barbeiro} · ${horaMinuto(a.dataHora)}', style: Estilos.corpo(14, cor: Cores.textoSec)),
                      const SizedBox(height: 8),
                      SeloStatus(a.status),
                    ]),
                  ),
                  Text(formatarPreco(a.valorTotal), style: Estilos.corpo(16, cor: Cores.dourado, peso: FontWeight.w700)),
                ]),
                if (acoes) ...[
                  const SizedBox(height: 12),
                  Row(mainAxisAlignment: MainAxisAlignment.end, children: [
                    BotaoTexto('Editar', onPressed: onEditar),
                    const SizedBox(width: 8),
                    OutlinedButton(
                      onPressed: onCancelar,
                      style: OutlinedButton.styleFrom(
                        foregroundColor: Cores.erro,
                        backgroundColor: Cores.erroFundo,
                        side: const BorderSide(color: Cores.erro),
                        minimumSize: const Size(96, 48),
                        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                        textStyle: Estilos.corpo(16, peso: FontWeight.w600),
                      ),
                      child: const Text('Cancelar'),
                    ),
                  ]),
                ],
              ]),
            ),
          ),
        ),
      );
}
