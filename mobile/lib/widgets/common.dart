import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../theme.dart';

// ---------- formatação ----------

String formatarPreco(double? valor) {
  if (valor == null) return 'A consultar';
  final inteiro = valor == valor.roundToDouble();
  return 'R\$ ${inteiro ? valor.toStringAsFixed(0) : valor.toStringAsFixed(2).replaceAll('.', ',')}';
}

String formatarDuracao(int minutos) {
  if (minutos < 60) return '$minutos min';
  final h = minutos ~/ 60, m = minutos % 60;
  return m == 0 ? '$h h' : '$h h $m min';
}

String _maiuscula(String s) => s.isEmpty ? s : s[0].toUpperCase() + s.substring(1);

String diaSemanaCompleto(DateTime d) => _maiuscula(DateFormat("EEEE, dd/MM/yyyy", 'pt_BR').format(d));
String diaCurto(DateTime d) => _maiuscula(DateFormat("EEE, dd/MM", 'pt_BR').format(d).replaceAll('.', ''));
String horaMinuto(DateTime d) => DateFormat('HH:mm').format(d);

// ---------- botões ----------

class BotaoPrimario extends StatelessWidget {
  final String texto;
  final VoidCallback? onPressed;
  final bool carregando;
  const BotaoPrimario(this.texto, {super.key, this.onPressed, this.carregando = false});

  @override
  Widget build(BuildContext context) => SizedBox(
        height: 48,
        width: double.infinity,
        child: FilledButton(
          onPressed: carregando ? null : onPressed,
          style: FilledButton.styleFrom(
            backgroundColor: Cores.dourado,
            foregroundColor: Cores.sobreDourado,
            disabledBackgroundColor: Cores.bordaForte,
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
            textStyle: Estilos.corpo(16, peso: FontWeight.w600),
          ),
          child: carregando
              ? const SizedBox(
                  width: 20, height: 20,
                  child: CircularProgressIndicator(strokeWidth: 2, color: Cores.sobreDourado))
              : Text(texto),
        ),
      );
}

class BotaoContorno extends StatelessWidget {
  final String texto;
  final VoidCallback? onPressed;
  final Color cor;
  final Color? fundo;
  const BotaoContorno(this.texto, {super.key, this.onPressed, this.cor = Cores.dourado, this.fundo});

  @override
  Widget build(BuildContext context) => SizedBox(
        height: 48,
        width: double.infinity,
        child: OutlinedButton(
          onPressed: onPressed,
          style: OutlinedButton.styleFrom(
            foregroundColor: cor,
            backgroundColor: fundo,
            side: BorderSide(color: cor),
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
            textStyle: Estilos.corpo(16, peso: FontWeight.w600),
          ),
          child: Text(texto),
        ),
      );
}

class BotaoTexto extends StatelessWidget {
  final String texto;
  final VoidCallback? onPressed;
  const BotaoTexto(this.texto, {super.key, this.onPressed});

  @override
  Widget build(BuildContext context) => TextButton(
        onPressed: onPressed,
        style: TextButton.styleFrom(
          foregroundColor: Cores.dourado,
          minimumSize: const Size(48, 48),
          textStyle: Estilos.corpo(16, peso: FontWeight.w600),
        ),
        child: Text(texto),
      );
}

// ---------- campos ----------

class CampoTexto extends StatelessWidget {
  final String rotulo;
  final TextEditingController controller;
  final TextInputType? teclado;
  final bool senha;
  final String? erro;
  final ValueChanged<String>? onChanged;
  final String? dica;
  final bool habilitado;
  const CampoTexto({
    super.key,
    required this.rotulo,
    required this.controller,
    this.teclado,
    this.senha = false,
    this.erro,
    this.onChanged,
    this.dica,
    this.habilitado = true,
  });

  @override
  Widget build(BuildContext context) => _CampoTextoEstado(this);
}

class _CampoTextoEstado extends StatefulWidget {
  final CampoTexto c;
  const _CampoTextoEstado(this.c);
  @override
  State<_CampoTextoEstado> createState() => _CampoTextoEstadoState();
}

class _CampoTextoEstadoState extends State<_CampoTextoEstado> {
  bool _oculta = true;

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    final temErro = c.erro != null;
    final cor = temErro ? Cores.erro : Cores.borda;
    OutlineInputBorder borda(Color cor, [double w = 1]) => OutlineInputBorder(
        borderRadius: BorderRadius.circular(8), borderSide: BorderSide(color: cor, width: w));
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(c.rotulo, style: Estilos.corpo(14, peso: FontWeight.w500)),
        const SizedBox(height: 8),
        TextField(
          controller: c.controller,
          enabled: c.habilitado,
          keyboardType: c.teclado,
          obscureText: c.senha && _oculta,
          onChanged: c.onChanged,
          style: Estilos.corpo(16),
          decoration: InputDecoration(
            hintText: c.dica,
            hintStyle: Estilos.corpo(16, cor: Cores.textoSec),
            filled: true,
            fillColor: Cores.elevada,
            contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
            enabledBorder: borda(cor),
            focusedBorder: borda(temErro ? Cores.erro : Cores.dourado, 2),
            suffixIcon: c.senha
                ? IconButton(
                    tooltip: _oculta ? 'Mostrar senha' : 'Ocultar senha',
                    icon: Icon(_oculta ? Icons.visibility_outlined : Icons.visibility_off_outlined,
                        color: Cores.textoSec),
                    onPressed: () => setState(() => _oculta = !_oculta),
                  )
                : null,
          ),
        ),
        if (temErro) ...[
          const SizedBox(height: 6),
          Row(children: [
            const Icon(Icons.warning_amber_rounded, size: 16, color: Cores.erro),
            const SizedBox(width: 6),
            Expanded(child: Text(c.erro!, style: Estilos.corpo(12, cor: Cores.erro))),
          ]),
        ],
      ],
    );
  }
}

// ---------- blocos ----------

enum TipoAviso { erro, info, sucesso }

class Aviso extends StatelessWidget {
  final String texto;
  final TipoAviso tipo;
  const Aviso(this.texto, {super.key, this.tipo = TipoAviso.info});

  @override
  Widget build(BuildContext context) {
    final (cor, fundo, icone) = switch (tipo) {
      TipoAviso.erro => (Cores.erro, Cores.erroFundo, Icons.error_outline),
      TipoAviso.sucesso => (Cores.sucesso, Cores.sucessoFundo, Icons.check_circle_outline),
      TipoAviso.info => (Cores.info, Cores.infoFundo, Icons.info_outline),
    };
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
          color: fundo, borderRadius: BorderRadius.circular(8), border: Border.all(color: cor)),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(icone, color: cor, size: 20),
        const SizedBox(width: 12),
        Expanded(child: Text(texto, style: Estilos.corpo(14))),
      ]),
    );
  }
}

class CartaoResumo extends StatelessWidget {
  final List<(String, String)> linhas;
  final bool ultimoDestacado;
  const CartaoResumo(this.linhas, {super.key, this.ultimoDestacado = false});

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 16),
        decoration: BoxDecoration(
            color: Cores.superficie,
            borderRadius: BorderRadius.circular(12),
            border: Border.all(color: Cores.borda)),
        child: Column(children: [
          for (var i = 0; i < linhas.length; i++) ...[
            if (i > 0) const Divider(height: 1, color: Cores.borda),
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 14),
              child: Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                Text(linhas[i].$1, style: Estilos.corpo(14, cor: Cores.textoSec)),
                const SizedBox(width: 16),
                Flexible(
                  child: Text(
                    linhas[i].$2,
                    textAlign: TextAlign.right,
                    style: ultimoDestacado && i == linhas.length - 1
                        ? Estilos.corpo(18, cor: Cores.dourado, peso: FontWeight.w700)
                        : Estilos.corpo(16),
                  ),
                ),
              ]),
            ),
          ],
        ]),
      );
}

class SeloStatus extends StatelessWidget {
  final String status;
  const SeloStatus(this.status, {super.key});

  @override
  Widget build(BuildContext context) {
    final (cor, fundo, icone, rotulo) = switch (status) {
      'Confirmado' => (Cores.sucesso, Cores.sucessoFundo, Icons.check_circle_outline, 'Confirmado'),
      'Cancelado' => (Cores.erro, Cores.erroFundo, Icons.cancel_outlined, 'Cancelado'),
      _ => (Cores.textoSec, Cores.elevada, Icons.task_alt, 'Concluído'),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
          color: fundo, borderRadius: BorderRadius.circular(999), border: Border.all(color: cor)),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        Icon(icone, size: 16, color: cor),
        const SizedBox(width: 6),
        Text(rotulo, style: Estilos.corpo(14, cor: cor)),
      ]),
    );
  }
}

class Marca extends StatelessWidget {
  final double tamanho;
  const Marca({super.key, this.tamanho = 48});

  @override
  Widget build(BuildContext context) => Container(
        width: tamanho,
        height: tamanho,
        alignment: Alignment.center,
        decoration: BoxDecoration(color: Cores.dourado, borderRadius: BorderRadius.circular(tamanho / 6)),
        child: Text('JL', style: Estilos.titulo(tamanho * 0.58, cor: Cores.sobreDourado)),
      );
}

class FotoPlaceholder extends StatelessWidget {
  final double tamanho;
  const FotoPlaceholder(this.tamanho, {super.key});

  @override
  Widget build(BuildContext context) => Container(
        width: tamanho,
        height: tamanho,
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(8),
          gradient: const LinearGradient(
              begin: Alignment.topLeft, end: Alignment.bottomRight, colors: [Cores.elevada, Cores.douradoFundo], stops: [0, 0.71]),
        ),
        child: const Icon(Icons.image_outlined, color: Cores.textoSec, size: 24),
      );
}

/// Tela inteira de estado (erro de API, lista vazia).
class EstadoTela extends StatelessWidget {
  final IconData icone;
  final Color cor;
  final Color fundo;
  final String titulo;
  final String mensagem;
  final String? acao;
  final VoidCallback? onAcao;
  const EstadoTela({
    super.key,
    required this.icone,
    required this.titulo,
    required this.mensagem,
    this.cor = Cores.dourado,
    this.fundo = Cores.douradoFundo,
    this.acao,
    this.onAcao,
  });

  @override
  Widget build(BuildContext context) => Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            Container(
              width: 88, height: 88,
              decoration: BoxDecoration(color: fundo, shape: BoxShape.circle, border: Border.all(color: cor)),
              child: Icon(icone, color: cor, size: 40),
            ),
            const SizedBox(height: 24),
            Text(titulo.toUpperCase(), textAlign: TextAlign.center, style: Estilos.titulo(28)),
            const SizedBox(height: 12),
            Text(mensagem, textAlign: TextAlign.center, style: Estilos.corpo(16, cor: Cores.textoSec)),
            if (acao != null) ...[
              const SizedBox(height: 24),
              FilledButton(
                onPressed: onAcao,
                style: FilledButton.styleFrom(
                  backgroundColor: Cores.dourado,
                  foregroundColor: Cores.sobreDourado,
                  minimumSize: const Size(160, 48),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
                  textStyle: Estilos.corpo(16, peso: FontWeight.w600),
                ),
                child: Text(acao!),
              ),
            ],
          ]),
        ),
      );
}

class Carregando extends StatelessWidget {
  const Carregando({super.key});

  @override
  Widget build(BuildContext context) => const Center(child: CircularProgressIndicator(color: Cores.dourado));
}

/// Esqueleto da lista de serviços (tela 15).
class EsqueletoLista extends StatelessWidget {
  const EsqueletoLista({super.key});

  @override
  Widget build(BuildContext context) {
    Widget barra(double w, double h) => Container(
        width: w, height: h,
        decoration: BoxDecoration(color: Cores.elevada, borderRadius: BorderRadius.circular(4)));
    return Column(children: [
      for (var i = 0; i < 5; i++)
        Container(
          height: 98,
          margin: const EdgeInsets.only(bottom: 12),
          padding: const EdgeInsets.all(13),
          decoration: BoxDecoration(
              color: Cores.superficie, borderRadius: BorderRadius.circular(12), border: Border.all(color: Cores.borda)),
          child: Row(children: [
            Container(width: 72, height: 72, decoration: BoxDecoration(color: Cores.elevada, borderRadius: BorderRadius.circular(8))),
            const SizedBox(width: 12),
            Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.start, children: [
              barra(60, 12), const SizedBox(height: 8), barra(150, 18), const SizedBox(height: 8), barra(80, 14),
            ]),
            const Spacer(),
            barra(52, 20),
          ]),
        ),
    ]);
  }
}

void mostrarErroSnack(BuildContext context, String titulo, String detalhe) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(
      content: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(titulo, style: Estilos.corpo(14, cor: Cores.erro, peso: FontWeight.w600)),
        Text(detalhe, style: Estilos.corpo(14)),
      ]),
    ));
}
