import 'dart:async';
import 'package:flutter/material.dart';
import '../theme.dart';
import '../widgets/common.dart';
import 'login_screen.dart';

class SplashScreen extends StatefulWidget {
  const SplashScreen({super.key});

  @override
  State<SplashScreen> createState() => _SplashScreenState();
}

class _SplashScreenState extends State<SplashScreen> {
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    // Sem sessão guardada (marco 3 guarda o token), a splash sempre leva ao login.
    _timer = Timer(const Duration(milliseconds: 1500), () {
      if (!mounted) return;
      Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => const LoginScreen()));
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        body: Container(
          decoration: const BoxDecoration(
            gradient: LinearGradient(
                begin: Alignment.topCenter, end: Alignment.bottomCenter, colors: [Cores.fundo, Cores.douradoFundo]),
          ),
          child: SafeArea(
            child: Column(children: [
              const Spacer(flex: 5),
              const Marca(tamanho: 96),
              const SizedBox(height: 16),
              Text('BARBEARIA JLMGG', style: Estilos.titulo(44)),
              const SizedBox(height: 8),
              Text('Estilo e tradição em cada corte', style: Estilos.corpo(14, cor: Cores.textoSec)),
              const Spacer(flex: 5),
              Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                const SizedBox(width: 16, height: 16, child: CircularProgressIndicator(strokeWidth: 2, color: Cores.dourado)),
                const SizedBox(width: 8),
                Text('Carregando…', style: Estilos.corpo(14, cor: Cores.textoSec)),
              ]),
              const SizedBox(height: 40),
            ]),
          ),
        ),
      );
}
