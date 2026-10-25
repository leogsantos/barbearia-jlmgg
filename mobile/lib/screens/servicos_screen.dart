import 'package:flutter/material.dart';
import '../app_state.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'servico_detalhe_screen.dart';
import 'sessao.dart';

class ServicosScreen extends StatefulWidget {
  const ServicosScreen({super.key});

  @override
  State<ServicosScreen> createState() => _ServicosScreenState();
}

class _ServicosScreenState extends State<ServicosScreen> {
  List<Servico>? _servicos;
  List<Categoria> _categorias = [];
  bool _carregando = true;
  bool _erro = false;
  int? _categoriaId;
  String _busca = '';

  @override
  void initState() {
    super.initState();
    _carregar();
  }

  Future<void> _carregar() async {
    if (_servicos == null) setState(() => _carregando = true);
    try {
      final r = await Future.wait([app.repo.categorias(), app.repo.servicos()]);
      if (!mounted) return;
      setState(() {
        _categorias = r[0] as List<Categoria>;
        _servicos = r[1] as List<Servico>;
        _erro = false;
      });
    } catch (e) {
      if (!mounted || tratarSessaoExpirada(context, e)) return;
      if (_servicos == null) {
        setState(() => _erro = true);
      } else {
        mostrarErroSnack(context, 'Não foi possível atualizar', 'Mostrando os dados da última sincronização.');
      }
    } finally {
      if (mounted) setState(() => _carregando = false);
    }
  }

  List<Servico> get _filtrados => (_servicos ?? [])
      .where((s) => _categoriaId == null || s.categoriaId == _categoriaId)
      .where((s) => s.nome.toLowerCase().contains(_busca.toLowerCase()))
      .toList();

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('SERVIÇOS')),
        body: _corpo(),
      );

  Widget _corpo() {
    if (_erro) {
      return EstadoTela(
        icone: Icons.wifi_off,
        cor: Cores.erro,
        fundo: Cores.erroFundo,
        titulo: 'Não conseguimos falar com o servidor',
        mensagem: 'O servidor não respondeu. Confira sua internet e tente de novo. Se continuar, ele pode estar fora do ar.',
        acao: 'Tentar de novo',
        onAcao: () {
          setState(() {
            _erro = false;
            _carregando = true;
          });
          _carregar();
        },
      );
    }
    return RefreshIndicator(
      color: Cores.dourado,
      backgroundColor: Cores.elevada,
      onRefresh: _carregar,
      child: ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.all(16),
        children: [
          TextField(
            onChanged: (v) => setState(() => _busca = v),
            style: Estilos.corpo(16),
            decoration: InputDecoration(
              hintText: 'Buscar serviço',
              hintStyle: Estilos.corpo(16, cor: Cores.textoSec),
              prefixIcon: const Icon(Icons.search, color: Cores.textoSec),
              filled: true,
              fillColor: Cores.elevada,
              contentPadding: const EdgeInsets.symmetric(vertical: 16),
              enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(999), borderSide: const BorderSide(color: Cores.borda)),
              focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(999), borderSide: const BorderSide(color: Cores.dourado, width: 2)),
            ),
          ),
          const SizedBox(height: 12),
          SizedBox(
            height: 44,
            child: ListView(scrollDirection: Axis.horizontal, children: [
              _Chip('Todos', _categoriaId == null, () => setState(() => _categoriaId = null)),
              for (final c in _categorias)
                _Chip(c.nome, _categoriaId == c.id, () => setState(() => _categoriaId = c.id)),
            ]),
          ),
          const SizedBox(height: 12),
          if (_carregando && _servicos == null)
            const EsqueletoLista()
          else if (_filtrados.isEmpty)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 48),
              child: Center(child: Text('Nenhum serviço encontrado.', style: Estilos.corpo(16, cor: Cores.textoSec))),
            )
          else
            for (final s in _filtrados) _ItemServico(s),
        ],
      ),
    );
  }
}

class _Chip extends StatelessWidget {
  final String rotulo;
  final bool ativo;
  final VoidCallback onTap;
  const _Chip(this.rotulo, this.ativo, this.onTap);

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(right: 8),
        child: InkWell(
          borderRadius: BorderRadius.circular(999),
          onTap: onTap,
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            decoration: BoxDecoration(
              color: ativo ? Cores.douradoFundo : null,
              borderRadius: BorderRadius.circular(999),
              border: Border.all(color: ativo ? Cores.dourado : Cores.bordaForte),
            ),
            child: Row(children: [
              if (ativo) ...[const Icon(Icons.check, size: 16, color: Cores.dourado), const SizedBox(width: 8)],
              Text(rotulo, style: Estilos.corpo(14, cor: ativo ? Cores.dourado : Cores.textoSec, peso: FontWeight.w500)),
            ]),
          ),
        ),
      );
}

class _ItemServico extends StatelessWidget {
  final Servico s;
  const _ItemServico(this.s);

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: Material(
          color: Cores.superficie,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: const BorderSide(color: Cores.borda)),
          child: InkWell(
            borderRadius: BorderRadius.circular(12),
            onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => ServicoDetalheScreen(s))),
            child: Padding(
              padding: const EdgeInsets.all(12),
              child: Row(children: [
                const FotoPlaceholder(72),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(s.categoria.toUpperCase(), style: Estilos.corpo(12, cor: Cores.dourado)),
                    Text(s.nome, maxLines: 1, overflow: TextOverflow.ellipsis, style: Estilos.corpo(18, peso: FontWeight.w600)),
                    Row(children: [
                      const Icon(Icons.schedule, size: 16, color: Cores.textoSec),
                      const SizedBox(width: 4),
                      Text(formatarDuracao(s.duracaoMinutos), style: Estilos.corpo(14, cor: Cores.textoSec)),
                    ]),
                  ]),
                ),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text(formatarPreco(s.preco), style: Estilos.corpo(s.preco == null ? 14 : 18, cor: Cores.dourado, peso: FontWeight.w700)),
                  const SizedBox(height: 4),
                  const Icon(Icons.chevron_right, color: Cores.textoSec),
                ]),
              ]),
            ),
          ),
        ),
      );
}
