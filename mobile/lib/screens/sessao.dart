import 'package:flutter/material.dart';
import '../app_state.dart';
import '../data/repository.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'login_screen.dart';

/// Se o erro for 401 com token, avisa e volta para o login. Devolve true quando tratou.
bool tratarSessaoExpirada(BuildContext context, Object erro) {
  if (erro is! SessaoExpiradaException) return false;
  showModalBottomSheet<void>(
    context: context,
    isDismissible: false,
    enableDrag: false,
    builder: (sheet) => Padding(
      padding: const EdgeInsets.all(24),
      child: Column(mainAxisSize: MainAxisSize.min, children: [
        const Icon(Icons.lock_clock_outlined, color: Cores.info, size: 40),
        const SizedBox(height: 16),
        Text('SUA SESSÃO EXPIROU', style: Estilos.titulo(28)),
        const SizedBox(height: 8),
        Text('Por segurança, entre de novo para continuar.',
            textAlign: TextAlign.center, style: Estilos.corpo(16, cor: Cores.textoSec)),
        const SizedBox(height: 24),
        BotaoPrimario('Entrar novamente', onPressed: () {
          app.sair();
          Navigator.of(context).pushAndRemoveUntil(
            MaterialPageRoute(builder: (_) => const LoginScreen(sessaoExpirada: true)),
            (_) => false,
          );
        }),
      ]),
    ),
  );
  return true;
}
