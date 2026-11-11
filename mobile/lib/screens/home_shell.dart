import 'package:flutter/material.dart';
import 'agendamentos_screen.dart';
import 'perfil_screen.dart';
import 'servicos_screen.dart';

/// Barra inferior com as telas principais. O Figma desenha 4 abas (com "Início"),
/// mas o fluxo de navegação só tem 3 destinos; "Início" ficaria sem tela.
class HomeShell extends StatefulWidget {
  final int abaInicial;
  const HomeShell({super.key, this.abaInicial = 0});

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  late int _aba = widget.abaInicial;

  @override
  Widget build(BuildContext context) => Scaffold(
        body: IndexedStack(index: _aba, children: [
          const ServicosScreen(),
          AgendamentosScreen(ativa: _aba == 1, onAgendar: () => setState(() => _aba = 0)),
          const PerfilScreen(),
        ]),
        bottomNavigationBar: NavigationBar(
          selectedIndex: _aba,
          onDestinationSelected: (i) => setState(() => _aba = i),
          destinations: const [
            NavigationDestination(icon: Icon(Icons.content_cut), label: 'Serviços'),
            NavigationDestination(icon: Icon(Icons.calendar_today_outlined), label: 'Agendamentos'),
            NavigationDestination(icon: Icon(Icons.person_outline), label: 'Perfil'),
          ],
        ),
      );
}
