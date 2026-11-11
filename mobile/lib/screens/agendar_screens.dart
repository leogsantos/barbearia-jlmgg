import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../app_state.dart';
import '../data/mock_repository.dart' show mesmoDia;
import '../data/repository.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'home_shell.dart';
import 'sessao.dart';

/// Escolhas acumuladas ao longo dos 4 passos (serviço, barbeiro, data/hora, revisão).
class AgendamentoDraft {
  final Servico servico;
  final int? editandoId;
  Barbeiro? barbeiro;
  DateTime? dia;
  String? hora;
  AgendamentoDraft({required this.servico, this.editandoId, this.barbeiro, this.dia, this.hora});

  DateTime? get dataHora {
    if (dia == null || hora == null) return null;
    final p = hora!.split(':');
    return DateTime(dia!.year, dia!.month, dia!.day, int.parse(p[0]), int.parse(p[1]));
  }
}

class _Progresso extends StatelessWidget {
  final int passo;
  const _Progresso(this.passo);

  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text('PASSO $passo DE 4', style: Estilos.corpo(14, cor: Cores.dourado)),
        const SizedBox(height: 8),
        Row(children: [
          for (var i = 1; i <= 4; i++) ...[
            if (i > 1) const SizedBox(width: 4),
            Expanded(
              child: Container(
                height: 4,
                decoration: BoxDecoration(
                    color: i <= passo ? Cores.dourado : Cores.borda, borderRadius: BorderRadius.circular(2)),
              ),
            ),
          ],
        ]),
      ]);
}

Widget _barraInferior(Widget botao) => SafeArea(child: Padding(padding: const EdgeInsets.all(16), child: botao));

AppBar _barra(BuildContext context, String titulo) => AppBar(
      leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Voltar', onPressed: () => Navigator.of(context).pop()),
      title: Text(titulo),
    );

// ---------------------------------------------------------------- passo 2

class BarbeiroScreen extends StatefulWidget {
  final AgendamentoDraft draft;
  const BarbeiroScreen(this.draft, {super.key});

  @override
  State<BarbeiroScreen> createState() => _BarbeiroScreenState();
}

class _BarbeiroScreenState extends State<BarbeiroScreen> {
  List<Barbeiro>? _barbeiros;
  bool _erro = false;

  @override
  void initState() {
    super.initState();
    _carregar();
  }

  Future<void> _carregar() async {
    setState(() => _erro = false);
    try {
      final b = await app.repo.barbeiros();
      if (mounted) setState(() => _barbeiros = b);
    } catch (e) {
      if (!mounted || tratarSessaoExpirada(context, e)) return;
      setState(() => _erro = true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final d = widget.draft;
    return Scaffold(
      appBar: _barra(context, 'BARBEIRO'),
      body: _erro
          ? EstadoTela(
              icone: Icons.wifi_off, cor: Cores.erro, fundo: Cores.erroFundo,
              titulo: 'Não foi possível carregar', mensagem: 'Confira sua internet e tente de novo.',
              acao: 'Tentar de novo', onAcao: _carregar)
          : _barbeiros == null
              ? const Carregando()
              : ListView(padding: const EdgeInsets.all(16), children: [
                  _Progresso(2),
                  const SizedBox(height: 12),
                  Text('ESCOLHA O BARBEIRO', style: Estilos.titulo(44)),
                  const SizedBox(height: 12),
                  for (final b in _barbeiros!)
                    _ItemBarbeiro(b, d.barbeiro?.id == b.id, () => setState(() => d.barbeiro = b)),
                ]),
      bottomNavigationBar: _barraInferior(BotaoPrimario(
        'Continuar',
        onPressed: d.barbeiro == null
            ? null
            : () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => DataHoraScreen(d))),
      )),
    );
  }
}

class _ItemBarbeiro extends StatelessWidget {
  final Barbeiro b;
  final bool selecionado;
  final VoidCallback onTap;
  const _ItemBarbeiro(this.b, this.selecionado, this.onTap);

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: Material(
          color: Cores.superficie,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
            side: BorderSide(color: selecionado ? Cores.dourado : Cores.borda, width: selecionado ? 2 : 1),
          ),
          child: InkWell(
            borderRadius: BorderRadius.circular(12),
            onTap: onTap,
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Row(children: [
                const FotoPlaceholder(56),
                const SizedBox(width: 12),
                Expanded(child: Text(b.nome, style: Estilos.corpo(18, peso: FontWeight.w600))),
                Icon(selecionado ? Icons.check_circle : Icons.radio_button_unchecked,
                    color: selecionado ? Cores.dourado : Cores.bordaForte, size: 28),
              ]),
            ),
          ),
        ),
      );
}

// ---------------------------------------------------------------- passo 3

class DataHoraScreen extends StatefulWidget {
  final AgendamentoDraft draft;
  const DataHoraScreen(this.draft, {super.key});

  @override
  State<DataHoraScreen> createState() => _DataHoraScreenState();
}

class _DataHoraScreenState extends State<DataHoraScreen> {
  static final List<String> _horarios = [
    for (var h = 9; h < 19; h++) ...['${h.toString().padLeft(2, '0')}:00', '${h.toString().padLeft(2, '0')}:30'],
  ];

  late DateTime _mes;
  Set<String> _ocupados = {};
  bool _carregandoHorarios = false;
  String? _erro;
  final _chaveHorarios = GlobalKey();

  AgendamentoDraft get d => widget.draft;

  @override
  void initState() {
    super.initState();
    final base = d.dia ?? DateTime.now();
    _mes = DateTime(base.year, base.month);
    if (d.dia != null) _carregarHorarios();
  }

  Future<void> _carregarHorarios() async {
    setState(() {
      _carregandoHorarios = true;
      _erro = null;
    });
    try {
      final o = await app.repo.horariosOcupados(d.barbeiro!.id, d.dia!);
      if (mounted) setState(() => _ocupados = o);
    } catch (e) {
      if (!mounted || tratarSessaoExpirada(context, e)) return;
      setState(() => _erro = 'Não foi possível carregar os horários.');
    } finally {
      if (mounted) setState(() => _carregandoHorarios = false);
    }
  }

  bool _passado(String hora) {
    final agora = DateTime.now();
    if (!mesmoDia(d.dia!, agora)) return false;
    final p = hora.split(':');
    return DateTime(agora.year, agora.month, agora.day, int.parse(p[0]), int.parse(p[1])).isBefore(agora);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: _barra(context, 'DATA E HORÁRIO'),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          _Progresso(3),
          const SizedBox(height: 12),
          _Calendario(
            mes: _mes,
            selecionado: d.dia,
            onMes: (m) => setState(() => _mes = m),
            onDia: (dia) {
              setState(() {
                d.dia = dia;
                d.hora = null;
              });
              _carregarHorarios();
              // Os horários ficam abaixo do calendário: leva a tela até eles.
              WidgetsBinding.instance.addPostFrameCallback((_) {
                final alvo = _chaveHorarios.currentContext;
                if (alvo != null) Scrollable.ensureVisible(alvo, duration: const Duration(milliseconds: 300));
              });
            },
          ),
          if (d.dia != null) ...[
            const SizedBox(height: 16),
            Text(key: _chaveHorarios, 'Horários disponíveis · ${DateFormat("EEEE, dd/MM", 'pt_BR').format(d.dia!)}',
                style: Estilos.corpo(18, peso: FontWeight.w500)),
            const SizedBox(height: 12),
            if (_carregandoHorarios)
              const Padding(padding: EdgeInsets.all(16), child: Carregando())
            else if (_erro != null)
              Aviso(_erro!, tipo: TipoAviso.erro)
            else
              Wrap(spacing: 14, runSpacing: 8, children: [
                for (final h in _horarios)
                  _ChipHorario(
                    h,
                    selecionado: d.hora == h,
                    indisponivel: _ocupados.contains(h) || _passado(h),
                    onTap: () => setState(() => d.hora = h),
                  ),
              ]),
          ],
        ]),
        bottomNavigationBar: _barraInferior(BotaoPrimario(
          d.dia == null ? 'Escolha o dia' : (d.hora == null ? 'Escolha um horário' : 'Continuar'),
          onPressed: d.dataHora == null
              ? null
              : () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => RevisarScreen(d))),
        )),
      );
}

class _ChipHorario extends StatelessWidget {
  final String hora;
  final bool selecionado;
  final bool indisponivel;
  final VoidCallback onTap;
  const _ChipHorario(this.hora, {required this.selecionado, required this.indisponivel, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final largura = (MediaQuery.of(context).size.width - 32 - 28) / 3;
    return SizedBox(
      width: largura,
      height: 44,
      child: Material(
        color: selecionado ? Cores.dourado : Colors.transparent,
        shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(8),
            side: BorderSide(color: selecionado ? Cores.dourado : Cores.borda)),
        child: InkWell(
          borderRadius: BorderRadius.circular(8),
          onTap: indisponivel ? null : onTap,
          child: Center(
            child: Row(mainAxisSize: MainAxisSize.min, children: [
              if (selecionado) const Icon(Icons.check, size: 16, color: Cores.sobreDourado),
              if (selecionado) const SizedBox(width: 4),
              Text(
                hora,
                style: Estilos.corpo(14, peso: FontWeight.w500,
                    cor: selecionado ? Cores.sobreDourado : (indisponivel ? Cores.bordaForte : Cores.texto))
                    .copyWith(decoration: indisponivel ? TextDecoration.lineThrough : null),
              ),
            ]),
          ),
        ),
      ),
    );
  }
}

class _Calendario extends StatelessWidget {
  final DateTime mes;
  final DateTime? selecionado;
  final ValueChanged<DateTime> onMes;
  final ValueChanged<DateTime> onDia;
  const _Calendario({required this.mes, required this.selecionado, required this.onMes, required this.onDia});

  @override
  Widget build(BuildContext context) {
    final hoje = DateTime.now();
    final hojeZerado = DateTime(hoje.year, hoje.month, hoje.day);
    final primeiro = DateTime(mes.year, mes.month);
    final diasNoMes = DateTime(mes.year, mes.month + 1, 0).day;
    final vazios = primeiro.weekday % 7; // domingo = 0
    final podeVoltar = DateTime(mes.year, mes.month).isAfter(DateTime(hoje.year, hoje.month));
    final celulas = <Widget>[
      for (var i = 0; i < vazios; i++) const SizedBox.shrink(),
      for (var dia = 1; dia <= diasNoMes; dia++)
        Builder(builder: (_) {
          final data = DateTime(mes.year, mes.month, dia);
          final passado = data.isBefore(hojeZerado);
          final sel = selecionado != null && mesmoDia(selecionado!, data);
          final ehHoje = mesmoDia(data, hojeZerado);
          return InkWell(
            borderRadius: BorderRadius.circular(8),
            onTap: passado ? null : () => onDia(data),
            child: Container(
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: sel ? Cores.dourado : null,
                borderRadius: BorderRadius.circular(8),
                border: ehHoje && !sel ? Border.all(color: Cores.dourado, width: 2) : null,
              ),
              child: Text('$dia',
                  style: Estilos.corpo(14,
                      peso: FontWeight.w500,
                      cor: sel ? Cores.sobreDourado : (passado ? Cores.bordaForte : Cores.texto))),
            ),
          );
        }),
    ];
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
          color: Cores.superficie, borderRadius: BorderRadius.circular(12), border: Border.all(color: Cores.borda)),
      child: Column(children: [
        Row(children: [
          IconButton.outlined(
            tooltip: 'Mês anterior',
            onPressed: podeVoltar ? () => onMes(DateTime(mes.year, mes.month - 1)) : null,
            icon: const Icon(Icons.chevron_left),
          ),
          Expanded(
            child: Text(DateFormat('MMMM yyyy', 'pt_BR').format(mes).toUpperCase(),
                textAlign: TextAlign.center, style: Estilos.titulo(24)),
          ),
          IconButton.outlined(
            tooltip: 'Próximo mês',
            onPressed: () => onMes(DateTime(mes.year, mes.month + 1)),
            icon: const Icon(Icons.chevron_right),
          ),
        ]),
        const SizedBox(height: 8),
        Row(children: [
          for (final l in ['D', 'S', 'T', 'Q', 'Q', 'S', 'S'])
            Expanded(child: Center(child: Text(l, style: Estilos.corpo(12, cor: Cores.textoSec)))),
        ]),
        const SizedBox(height: 4),
        GridView.count(
          crossAxisCount: 7,
          shrinkWrap: true,
          physics: const NeverScrollableScrollPhysics(),
          mainAxisSpacing: 4,
          crossAxisSpacing: 4,
          children: celulas,
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- passo 4

class RevisarScreen extends StatefulWidget {
  final AgendamentoDraft draft;
  const RevisarScreen(this.draft, {super.key});

  @override
  State<RevisarScreen> createState() => _RevisarScreenState();
}

class _RevisarScreenState extends State<RevisarScreen> {
  bool _enviando = false;
  String? _erro;

  AgendamentoDraft get d => widget.draft;

  Future<void> _confirmar() async {
    setState(() {
      _enviando = true;
      _erro = null;
    });
    try {
      final ag = d.editandoId == null
          ? await app.repo.criarAgendamento(servicoId: d.servico.id, barbeiroId: d.barbeiro!.id, dataHora: d.dataHora!)
          : await app.repo.alterarAgendamento(d.editandoId!,
              servicoId: d.servico.id, barbeiroId: d.barbeiro!.id, dataHora: d.dataHora!);
      if (!mounted) return;
      Navigator.of(context).pushAndRemoveUntil(
          MaterialPageRoute(builder: (_) => SucessoScreen(ag, alterado: d.editandoId != null)), (_) => false);
    } on ApiException catch (e) {
      if (mounted) setState(() => _erro = e.mensagem == 'Horário indisponível' ? 'Esse horário acabou de ser ocupado. Volte e escolha outro.' : e.mensagem);
    } catch (e) {
      if (mounted && !tratarSessaoExpirada(context, e)) setState(() => _erro = 'Não foi possível confirmar agora. Tente de novo.');
    } finally {
      if (mounted) setState(() => _enviando = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: _barra(context, 'REVISAR'),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          _Progresso(4),
          const SizedBox(height: 16),
          Text('CONFIRA OS DADOS', style: Estilos.titulo(44)),
          const SizedBox(height: 12),
          CartaoResumo([
            ('Serviço', '${d.servico.nome} · ${formatarDuracao(d.servico.duracaoMinutos)}'),
            ('Barbeiro', d.barbeiro!.nome),
            ('Data', diaSemanaCompleto(d.dia!)),
            ('Horário', d.hora!),
            ('Total', formatarPreco(d.servico.preco)),
          ], ultimoDestacado: true),
          const SizedBox(height: 16),
          if (_erro != null) ...[Aviso(_erro!, tipo: TipoAviso.erro), const SizedBox(height: 12)],
          const Aviso('Depois de confirmar, você pode editar ou cancelar em "Agendamentos".'),
        ]),
        bottomNavigationBar: _barraInferior(BotaoPrimario(
          d.editandoId == null ? 'Confirmar agendamento' : 'Salvar alterações',
          onPressed: _confirmar,
          carregando: _enviando,
        )),
      );
}

// ---------------------------------------------------------------- sucesso

class SucessoScreen extends StatelessWidget {
  final Agendamento agendamento;
  final bool alterado;
  const SucessoScreen(this.agendamento, {super.key, this.alterado = false});

  @override
  Widget build(BuildContext context) {
    void irPara(int aba) => Navigator.of(context)
        .pushAndRemoveUntil(MaterialPageRoute(builder: (_) => HomeShell(abaInicial: aba)), (_) => false);
    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(children: [
            const Spacer(),
            Container(
              width: 112, height: 112,
              decoration: BoxDecoration(color: Cores.sucessoFundo, shape: BoxShape.circle, border: Border.all(color: Cores.sucesso, width: 2)),
              child: const Icon(Icons.check_circle_outline, color: Cores.sucesso, size: 56),
            ),
            const SizedBox(height: 16),
            Text(alterado ? 'AGENDAMENTO\nALTERADO' : 'AGENDAMENTO\nCONFIRMADO', textAlign: TextAlign.center, style: Estilos.titulo(44)),
            const SizedBox(height: 12),
            Text('Seu horário foi reservado. Você pode acompanhar em "Agendamentos".',
                textAlign: TextAlign.center, style: Estilos.corpo(16, cor: Cores.textoSec)),
            const SizedBox(height: 16),
            CartaoResumo([
              ('Serviço', agendamento.servico),
              ('Barbeiro', agendamento.barbeiro),
              ('Quando', '${diaCurto(agendamento.dataHora)} · ${horaMinuto(agendamento.dataHora)}'),
            ]),
            const Spacer(),
            BotaoPrimario('Ver meus agendamentos', onPressed: () => irPara(1)),
            const SizedBox(height: 4),
            BotaoTexto('Voltar ao início', onPressed: () => irPara(0)),
          ]),
        ),
      ),
    );
  }
}
