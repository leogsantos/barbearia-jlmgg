import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../theme.dart';
import '../widgets/code_input.dart';
import '../widgets/common.dart';

/// Três passos do contrato: e-mail, código e nova senha.
class EsqueciSenhaScreen extends StatefulWidget {
  const EsqueciSenhaScreen({super.key});

  @override
  State<EsqueciSenhaScreen> createState() => _EsqueciSenhaScreenState();
}

class _EsqueciSenhaScreenState extends State<EsqueciSenhaScreen> {
  final _email = TextEditingController();
  final _nova = TextEditingController();
  final _confirmar = TextEditingController();
  int _passo = 0;
  String _codigo = '';
  String? _erro;
  bool _enviando = false;

  @override
  void dispose() {
    _email.dispose();
    _nova.dispose();
    _confirmar.dispose();
    super.dispose();
  }

  bool get _emailValido => RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(_email.text.trim());
  bool get _regraTamanho => _nova.text.length >= 8;
  bool get _regraLetra => RegExp(r'[A-Za-z]').hasMatch(_nova.text);
  bool get _regraNumero => RegExp(r'\d').hasMatch(_nova.text);

  Future<void> _executar(Future<void> Function() acao) async {
    setState(() {
      _enviando = true;
      _erro = null;
    });
    try {
      await acao();
    } on ApiException catch (e) {
      if (mounted) setState(() => _erro = e.mensagem);
    } finally {
      if (mounted) setState(() => _enviando = false);
    }
  }

  Future<void> _enviarCodigo() => _executar(() async {
        if (!_emailValido) throw const ApiException('Informe um e-mail válido.');
        await app.repo.esqueciSenha(_email.text.trim());
        if (mounted) setState(() => _passo = 1);
      });

  Future<void> _reenviar() => _executar(() async {
        await app.repo.esqueciSenha(_email.text.trim());
        if (mounted) {
          ScaffoldMessenger.of(context)
              .showSnackBar(SnackBar(content: Text('Enviamos um novo código.', style: Estilos.corpo(14))));
        }
      });

  Future<void> _salvar() => _executar(() async {
        if (!(_regraTamanho && _regraLetra && _regraNumero)) throw const ApiException('A senha não cumpre as regras abaixo.');
        if (_nova.text != _confirmar.text) throw const ApiException('As senhas não são iguais.');
        try {
          await app.repo.redefinirSenha(email: _email.text.trim(), codigo: _codigo, novaSenha: _nova.text);
        } on ApiException {
          if (mounted) setState(() => _passo = 1);
          rethrow;
        }
        if (mounted) Navigator.of(context).pop('Senha alterada. Entre com a nova senha.');
      });

  void _voltar() {
    if (_passo == 0) {
      Navigator.of(context).pop();
    } else {
      setState(() {
        _passo--;
        _erro = null;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final (titulo, subtitulo) = switch (_passo) {
      0 => ('SEU E-MAIL', 'Informe o e-mail da sua conta. Enviaremos um código para você.'),
      1 => ('DIGITE O CÓDIGO', 'Use o código de 6 dígitos que enviamos para o seu e-mail.'),
      _ => ('NOVA SENHA', 'Escolha uma senha nova para a sua conta.'),
    };
    return PopScope(
      canPop: _passo == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) _voltar();
      },
      child: Scaffold(
        appBar: AppBar(
          leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Voltar', onPressed: _voltar),
          title: const Text('ESQUECI A SENHA'),
        ),
        body: SafeArea(
          child: Column(children: [
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(16),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('PASSO ${_passo + 1} DE 3', style: Estilos.corpo(14, cor: Cores.dourado)),
                  const SizedBox(height: 8),
                  Text(titulo, style: Estilos.titulo(44)),
                  const SizedBox(height: 8),
                  Text(subtitulo, style: Estilos.corpo(16, cor: Cores.textoSec)),
                  const SizedBox(height: 16),
                  if (_erro != null)
                    Padding(padding: const EdgeInsets.only(bottom: 12), child: Aviso(_erro!, tipo: TipoAviso.erro)),
                  if (_passo == 0)
                    CampoTexto(
                        rotulo: 'E-mail', controller: _email, teclado: TextInputType.emailAddress, onChanged: (_) => setState(() {})),
                  if (_passo == 1) ...[
                    Aviso('Se esse e-mail existir, enviamos um código para ${_email.text.trim()}.'),
                    const SizedBox(height: 16),
                    CodigoInput(onChanged: (v) => setState(() => _codigo = v)),
                    const SizedBox(height: 16),
                    Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                      const Icon(Icons.schedule, size: 16, color: Cores.textoSec),
                      const SizedBox(width: 8),
                      Text('O código vale por 15 minutos.', style: Estilos.corpo(14, cor: Cores.textoSec)),
                    ]),
                  ],
                  if (_passo == 2) ...[
                    CampoTexto(rotulo: 'Nova senha', controller: _nova, senha: true, onChanged: (_) => setState(() {})),
                    const SizedBox(height: 12),
                    CampoTexto(rotulo: 'Confirmar nova senha', controller: _confirmar, senha: true),
                    const SizedBox(height: 16),
                    _Regra('Pelo menos 8 caracteres', _regraTamanho),
                    _Regra('Uma letra', _regraLetra),
                    _Regra('Um número', _regraNumero),
                  ],
                ]),
              ),
            ),
            Padding(
              padding: const EdgeInsets.all(16),
              child: Column(mainAxisSize: MainAxisSize.min, children: [
                if (_passo == 0)
                  BotaoPrimario('Enviar código', carregando: _enviando, onPressed: _emailValido ? _enviarCodigo : null),
                if (_passo == 1) ...[
                  BotaoPrimario('Verificar código',
                      onPressed: _codigo.length == 6 ? () => setState(() => _passo = 2) : null),
                  const SizedBox(height: 12),
                  BotaoContorno('Reenviar código', onPressed: _enviando ? null : _reenviar),
                ],
                if (_passo == 2) BotaoPrimario('Salvar nova senha', carregando: _enviando, onPressed: _salvar),
              ]),
            ),
          ]),
        ),
      ),
    );
  }
}

class _Regra extends StatelessWidget {
  final String texto;
  final bool ok;
  const _Regra(this.texto, this.ok);

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 8),
        child: Row(children: [
          Icon(ok ? Icons.check_circle : Icons.radio_button_unchecked, size: 18, color: ok ? Cores.sucesso : Cores.textoSec),
          const SizedBox(width: 8),
          Text(texto, style: Estilos.corpo(14, cor: ok ? Cores.texto : Cores.textoSec)),
        ]),
      );
}
