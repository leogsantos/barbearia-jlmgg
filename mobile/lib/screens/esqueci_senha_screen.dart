import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../theme.dart';
import '../widgets/code_input.dart';
import '../widgets/common.dart';

/// Três passos do contrato: e-mail, código e nova senha.
class EsqueciSenhaScreen extends StatefulWidget {
  final BarbershopRepository? repository;
  const EsqueciSenhaScreen({super.key, this.repository});

  @override
  State<EsqueciSenhaScreen> createState() => _EsqueciSenhaScreenState();
}

class _EsqueciSenhaScreenState extends State<EsqueciSenhaScreen> {
  final _email = TextEditingController();
  final _nova = TextEditingController();
  final _confirmar = TextEditingController();
  int _passo = 0;
  int _versaoCodigo = 0;
  String _emailSolicitado = '';
  String _codigo = '';
  String? _erro;
  bool _enviando = false;

  BarbershopRepository get _repo => widget.repository ?? app.repo;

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
    if (!mounted || _enviando) return;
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
        final email = _email.text.trim();
        _emailSolicitado = email;
        try {
          await _repo.esqueciSenha(email);
        } catch (_) {
          _emailSolicitado = '';
          rethrow;
        }
        if (mounted) {
          setState(() {
            _limparCredenciais();
            _passo = 1;
          });
        }
      });

  Future<void> _reenviar() => _executar(() async {
        final email = _emailSolicitado;
        await _repo.esqueciSenha(email);
        if (mounted) {
          setState(() {
            _limparCredenciais();
            _passo = 1;
          });
          ScaffoldMessenger.of(context).showSnackBar(SnackBar(
              backgroundColor: Cores.infoFundo,
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(12), side: const BorderSide(color: Cores.info)),
              content: Text('Solicitação de reenvio recebida. Aguarde ao menos um minuto antes de tentar novamente.',
                  style: Estilos.corpo(14))));
        }
      });

  Future<void> _salvar() => _executar(() async {
        if (!(_regraTamanho && _regraLetra && _regraNumero)) throw const ApiException('A senha não cumpre as regras abaixo.');
        if (_nova.text != _confirmar.text) throw const ApiException('As senhas não são iguais.');
        try {
          await _repo.redefinirSenha(email: _emailSolicitado, codigo: _codigo, novaSenha: _nova.text);
        } on ApiException {
          if (mounted) {
            setState(() {
              _limparCodigo();
              _passo = 1;
            });
          }
          rethrow;
        }
        if (mounted) Navigator.of(context).pop('Senha alterada. Entre com a nova senha.');
      });

  void _limparCodigo() {
    _codigo = '';
    // A chave reinicia também o TextEditingController interno das seis caixas.
    _versaoCodigo++;
  }

  void _limparCredenciais() {
    _limparCodigo();
    _nova.clear();
    _confirmar.clear();
  }

  void _alterarEmail() {
    if (_enviando) return;
    ScaffoldMessenger.of(context).hideCurrentSnackBar();
    setState(() {
      _emailSolicitado = '';
      _limparCredenciais();
      _erro = null;
      _passo = 0;
    });
  }

  void _continuar() {
    if (_enviando || _codigo.length != 6) return;
    setState(() {
      _erro = null;
      _passo = 2;
    });
  }

  void _voltar() {
    if (_enviando) return;
    if (_passo == 0) {
      Navigator.of(context).pop();
    } else if (_passo == 1) {
      _alterarEmail();
    } else {
      setState(() {
        _limparCredenciais();
        _passo = 1;
        _erro = null;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final (titulo, subtitulo) = switch (_passo) {
      0 => ('SEU E-MAIL', 'Informe o e-mail usado no cadastro para solicitar a recuperação.'),
      1 => ('DIGITE O CÓDIGO', 'Digite os 6 dígitos recebidos. O código será conferido ao salvar a nova senha.'),
      _ => ('NOVA SENHA', 'Escolha uma senha nova para a sua conta.'),
    };
    return PopScope(
      canPop: !_enviando && _passo == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) _voltar();
      },
      child: Scaffold(
        appBar: AppBar(
          leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Voltar', onPressed: _enviando ? null : _voltar),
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
                        rotulo: 'E-mail', controller: _email, teclado: TextInputType.emailAddress,
                        habilitado: !_enviando, onChanged: (_) => setState(() {})),
                  if (_passo > 0) ...[
                    const Aviso('Se houver uma conta ativa com este e-mail, confira as instruções na caixa de entrada ou no spam.'),
                    const SizedBox(height: 12),
                    Text('E-mail informado', style: Estilos.corpo(14, cor: Cores.textoSec)),
                    const SizedBox(height: 4),
                    Text(_emailSolicitado, style: Estilos.corpo(16, peso: FontWeight.w600)),
                    const SizedBox(height: 16),
                  ],
                  if (_passo == 1) ...[
                    CodigoInput(key: ValueKey('recuperacao-codigo-$_versaoCodigo'),
                        habilitado: !_enviando, onChanged: (v) => setState(() => _codigo = v)),
                    const SizedBox(height: 16),
                    Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                      const Icon(Icons.schedule, size: 16, color: Cores.textoSec),
                      const SizedBox(width: 8),
                      Text('O código vale por 15 minutos.', style: Estilos.corpo(14, cor: Cores.textoSec)),
                    ]),
                  ],
                  if (_passo == 2) ...[
                    CampoTexto(rotulo: 'Nova senha', controller: _nova, senha: true,
                        habilitado: !_enviando, onChanged: (_) => setState(() {})),
                    const SizedBox(height: 12),
                    CampoTexto(rotulo: 'Confirmar nova senha', controller: _confirmar, senha: true, habilitado: !_enviando),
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
                  BotaoPrimario('Continuar', onPressed: !_enviando && _codigo.length == 6 ? _continuar : null),
                  const SizedBox(height: 12),
                  BotaoContorno('Reenviar código', onPressed: _enviando ? null : _reenviar),
                ],
                if (_passo == 2) BotaoPrimario('Salvar nova senha', carregando: _enviando, onPressed: _salvar),
                if (_passo > 0) ...[
                  const SizedBox(height: 12),
                  BotaoContorno('Alterar e-mail', onPressed: _enviando ? null : _alterarEmail),
                ],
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
