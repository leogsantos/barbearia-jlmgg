import 'package:flutter/material.dart';
import '../models.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'agendar_screens.dart';

class ServicoDetalheScreen extends StatelessWidget {
  final Servico servico;
  const ServicoDetalheScreen(this.servico, {super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(
          leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Voltar', onPressed: () => Navigator.of(context).pop()),
          title: const Text('SERVIÇO'),
        ),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          Container(
            height: 200,
            decoration: BoxDecoration(
              borderRadius: BorderRadius.circular(12),
              gradient: const LinearGradient(
                  begin: Alignment.topLeft, end: Alignment.bottomRight, colors: [Cores.elevada, Cores.douradoFundo]),
            ),
            child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
              const Icon(Icons.image_outlined, color: Cores.textoSec, size: 32),
              Text('foto', style: Estilos.corpo(12, cor: Cores.textoSec)),
            ]),
          ),
          const SizedBox(height: 16),
          Text(servico.categoria.toUpperCase(), style: Estilos.corpo(14, cor: Cores.dourado)),
          const SizedBox(height: 8),
          Row(crossAxisAlignment: CrossAxisAlignment.center, children: [
            Expanded(child: Text(servico.nome.toUpperCase(), style: Estilos.titulo(44))),
            Text(formatarPreco(servico.preco), style: Estilos.titulo(servico.preco == null ? 24 : 32, cor: Cores.dourado)),
          ]),
          const SizedBox(height: 12),
          Row(children: [
            const Icon(Icons.schedule, size: 20, color: Cores.textoSec),
            const SizedBox(width: 8),
            Text('Duração aproximada: ${formatarDuracao(servico.duracaoMinutos)}', style: Estilos.corpo(16, cor: Cores.textoSec)),
          ]),
          if (servico.preco == null) ...[
            const SizedBox(height: 16),
            const Aviso('O valor deste serviço é combinado com o barbeiro depois do agendamento.'),
          ],
        ]),
        bottomNavigationBar: SafeArea(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: BotaoPrimario(
              'Agendar este serviço',
              onPressed: () => Navigator.of(context)
                  .push(MaterialPageRoute(builder: (_) => BarbeiroScreen(AgendamentoDraft(servico: servico)))),
            ),
          ),
        ),
      );
}
