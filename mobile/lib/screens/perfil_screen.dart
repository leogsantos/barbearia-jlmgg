import 'package:flutter/material.dart';
import '../app_state.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'login_screen.dart';

class PerfilScreen extends StatelessWidget {
  const PerfilScreen({super.key});

  String _iniciais(String nome) {
    final p = nome.trim().split(RegExp(r'\s+'));
    return (p.first[0] + (p.length > 1 ? p.last[0] : '')).toUpperCase();
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
        listenable: app,
        builder: (context, _) {
          final u = app.usuario;
          return Scaffold(
            appBar: AppBar(title: const Text('PERFIL')),
            body: u == null
                ? const SizedBox.shrink()
                : ListView(padding: const EdgeInsets.all(16), children: [
                    Center(
                      child: Container(
                        width: 88, height: 88,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(color: Cores.douradoFundo, shape: BoxShape.circle, border: Border.all(color: Cores.dourado, width: 2)),
                        child: Text(_iniciais(u.nome), style: Estilos.titulo(40, cor: Cores.dourado)),
                      ),
                    ),
                    const SizedBox(height: 8),
                    Center(child: Text(u.nome, style: Estilos.corpo(18, peso: FontWeight.w600))),
                    Center(child: Text(u.tipo, style: Estilos.corpo(14, cor: Cores.textoSec))),
                    const SizedBox(height: 16),
                    CartaoResumo([
                      ('Nome', u.nome),
                      ('E-mail', u.email),
                      ('Telefone', u.telefone ?? '—'),
                    ]),
                  ]),
            bottomNavigationBar: SafeArea(
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: BotaoContorno('Sair da conta', cor: Cores.erro, fundo: Cores.erroFundo, onPressed: () {
                  app.sair();
                  Navigator.of(context).pushAndRemoveUntil(
                      MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
                }),
              ),
            ),
          );
        },
      );
}
