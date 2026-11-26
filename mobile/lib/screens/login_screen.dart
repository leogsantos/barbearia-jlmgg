import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'cadastro_screen.dart';
import 'esqueci_senha_screen.dart';
import 'home_shell.dart';

class LoginScreen extends StatefulWidget {
  final bool sessaoExpirada;
  final String? mensagemSucesso;
  const LoginScreen({super.key, this.sessaoExpirada = false, this.mensagemSucesso});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _senha = TextEditingController();
  String? _erroApi;
  String? _erroSenha;
  String? _sucesso;
  bool _enviando = false;

  @override
  void initState() {
    super.initState();
    _sucesso = widget.mensagemSucesso;
  }

  @override
  void dispose() {
    _email.dispose();
    _senha.dispose();
    super.dispose();
  }

  void _mostrarSucesso(String mensagem) => setState(() {
        _sucesso = mensagem;
        _erroApi = null;
        _erroSenha = null;
      });

  Future<void> _entrar() async {
    setState(() {
      _erroSenha = _senha.text.isEmpty ? 'Confira sua senha' : null;
      _erroApi = null;
      _sucesso = null;
    });
    if (_erroSenha != null || _email.text.trim().isEmpty) {
      if (_email.text.trim().isEmpty) setState(() => _erroApi = 'Informe seu e-mail.');
      return;
    }
    setState(() => _enviando = true);
    try {
      await app.entrar(_email.text, _senha.text);
      if (!mounted) return;
      Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => const HomeShell()));
    } on ApiException catch (e) {
      if (mounted) setState(() => _erroApi = e.mensagem);
    } catch (_) {
      if (mounted) setState(() => _erroApi = 'Não foi possível entrar agora. Tente de novo.');
    } finally {
      if (mounted) setState(() => _enviando = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(24, 32, 24, 24),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              const Marca(),
              const SizedBox(width: 12),
              Text('BARBEARIA JLMGG', style: Estilos.titulo(24)),
            ]),
            const SizedBox(height: 12),
            Text(widget.sessaoExpirada ? 'ENTRE DE NOVO' : 'ENTRAR', style: Estilos.titulo(44)),
            const SizedBox(height: 8),
            Text(
              widget.sessaoExpirada
                  ? 'Sua sessão expirou. Entre para continuar.'
                  : 'Acesse sua conta para ver e marcar horários.',
              style: Estilos.corpo(16, cor: Cores.textoSec),
            ),
            const SizedBox(height: 12),
            if (widget.sessaoExpirada)
              const Padding(padding: EdgeInsets.only(bottom: 12), child: Aviso('Por segurança, sua sessão foi encerrada.')),
            if (_sucesso != null)
              Padding(padding: const EdgeInsets.only(bottom: 12), child: Aviso(_sucesso!, tipo: TipoAviso.sucesso)),
            if (_erroApi != null)
              Padding(padding: const EdgeInsets.only(bottom: 12), child: Aviso(_erroApi!, tipo: TipoAviso.erro)),
            CampoTexto(rotulo: 'E-mail', controller: _email, teclado: TextInputType.emailAddress),
            const SizedBox(height: 12),
            CampoTexto(rotulo: 'Senha', controller: _senha, senha: true, erro: _erroSenha),
            Align(
              alignment: Alignment.centerRight,
              child: BotaoTexto('Esqueci minha senha', onPressed: () async {
                final msg = await Navigator.of(context)
                    .push<String>(MaterialPageRoute(builder: (_) => const EsqueciSenhaScreen()));
                if (msg != null && mounted) _mostrarSucesso(msg);
              }),
            ),
            const SizedBox(height: 12),
            BotaoPrimario('Entrar', onPressed: _entrar, carregando: _enviando),
            const SizedBox(height: 12),
            BotaoContorno('Criar conta', onPressed: () async {
              final criada = await Navigator.of(context)
                  .push<bool>(MaterialPageRoute(builder: (_) => const CadastroScreen()));
              if (criada == true && mounted) _mostrarSucesso('Conta criada. Entre para continuar.');
            }),
          ]),
        ),
      ),
    );
  }
}
