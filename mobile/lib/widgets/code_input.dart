import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../theme.dart';

/// Seis caixas de código. Um TextField transparente por cima recebe a digitação.
class CodigoInput extends StatefulWidget {
  final ValueChanged<String> onChanged;
  final int tamanho;
  final bool habilitado;
  const CodigoInput({super.key, required this.onChanged, this.tamanho = 6, this.habilitado = true});

  @override
  State<CodigoInput> createState() => _CodigoInputState();
}

class _CodigoInputState extends State<CodigoInput> {
  final _controller = TextEditingController();
  final _foco = FocusNode();

  @override
  void initState() {
    super.initState();
    _foco.addListener(() => setState(() {}));
    _controller.addListener(() {
      setState(() {});
      widget.onChanged(_controller.text);
    });
  }

  @override
  void dispose() {
    _controller.dispose();
    _foco.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final texto = _controller.text;
    return SizedBox(
      height: 64,
      child: Stack(children: [
        Row(children: [
          for (var i = 0; i < widget.tamanho; i++) ...[
            if (i > 0) const SizedBox(width: 4),
            Expanded(
              child: Container(
                alignment: Alignment.center,
                decoration: BoxDecoration(
                  color: Cores.elevada,
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(
                    color: _foco.hasFocus && i == texto.length.clamp(0, widget.tamanho - 1)
                        ? Cores.dourado
                        : Cores.borda,
                    width: _foco.hasFocus && i == texto.length.clamp(0, widget.tamanho - 1) ? 2 : 1,
                  ),
                ),
                child: Text(i < texto.length ? texto[i] : '', style: Estilos.titulo(32)),
              ),
            ),
          ],
        ]),
        Positioned.fill(
          child: TextField(
            controller: _controller,
            enabled: widget.habilitado,
            focusNode: _foco,
            keyboardType: TextInputType.number,
            inputFormatters: [FilteringTextInputFormatter.digitsOnly, LengthLimitingTextInputFormatter(widget.tamanho)],
            enableInteractiveSelection: false,
            showCursor: false,
            style: const TextStyle(color: Colors.transparent),
            decoration: const InputDecoration(border: InputBorder.none, fillColor: Colors.transparent),
          ),
        ),
      ]),
    );
  }
}
