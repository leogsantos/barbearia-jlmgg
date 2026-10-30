import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../theme.dart';
import '../widgets/common.dart';

class CadastroScreen extends StatefulWidget {
  const CadastroScreen({super.key});

  @override
  State<CadastroScreen> createState() => _CadastroScreenState();
}

class _CadastroScreenState extends State<CadastroScreen> {
  final _nome = TextEditingController();
  final _email = TextEditingController();
  final _telefone = TextEditingController();
  final _senha = TextEditingController();
  final _confirmar = TextEditingController();
  final _erros = <String, String>{};
  String? _erroApi;
  bool _enviando = false;

  @override
  void dispose() {
    for (final c in [_nome, _email, _telefone, _senha, _confirmar]) {
      c.dispose();
    }
    super.dispose();
  }

  bool _validar() {
    _erros.clear();
    if (_nome.text.trim().isEmpty) _erros['nome'] = 'Informe seu nome';
    if (!RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(_email.text.trim())) _erros['email'] = 'Informe um e-mail válido';
    if (_telefone.text.replaceAll(RegExp(r'\D'), '').length < 10) _erros['telefone'] = 'Informe DDD e telefone';
    if (_senha.text.length < 8) _erros['senha'] = 'Use pelo menos 8 caracteres';
    if (_confirmar.text != _senha.text) _erros['confirmar'] = 'As senhas não são iguais';
    setState(() {});
    return _erros.isEmpty;
  }

  Future<void> _criar() async {
    _erroApi = null;
    if (!_validar()) return;
    setState(() => _enviando = true);
    try {
      await app.repo.cadastrar(
          nome: _nome.text.trim(), email: _email.text.trim(), telefone: _telefone.text.trim(), senha: _senha.text);
      if (mounted) Navigator.of(context).pop(true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _erroApi = e.mensagem);
    } finally {
      if (mounted) setState(() => _enviando = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('CRIAR CONTA')),
        body: SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('Preencha seus dados para marcar horários.', style: Estilos.corpo(16, cor: Cores.textoSec)),
            const SizedBox(height: 16),
            if (_erroApi != null) Padding(padding: const EdgeInsets.only(bottom: 12), child: Aviso(_erroApi!, tipo: TipoAviso.erro)),
            CampoTexto(rotulo: 'Nome completo', controller: _nome, erro: _erros['nome']),
            const SizedBox(height: 12),
            CampoTexto(rotulo: 'E-mail', controller: _email, teclado: TextInputType.emailAddress, erro: _erros['email']),
            const SizedBox(height: 12),
            CampoTexto(rotulo: 'Telefone', controller: _telefone, teclado: TextInputType.phone, dica: '(11) 90000-0000', erro: _erros['telefone']),
            const SizedBox(height: 12),
            CampoTexto(rotulo: 'Senha', controller: _senha, senha: true, erro: _erros['senha']),
            const SizedBox(height: 12),
            CampoTexto(rotulo: 'Confirmar senha', controller: _confirmar, senha: true, erro: _erros['confirmar']),
            const SizedBox(height: 24),
            BotaoPrimario('Criar conta', onPressed: _criar, carregando: _enviando),
          ]),
        ),
      );
}
