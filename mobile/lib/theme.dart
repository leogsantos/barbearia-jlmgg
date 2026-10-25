import 'package:flutter/material.dart';

// Tokens do Figma (página 00 Fundamentos).
class Cores {
  static const fundo = Color(0xFF0F0F10);
  static const superficie = Color(0xFF1A1A1C);
  static const elevada = Color(0xFF242427);
  static const borda = Color(0xFF34343A);
  static const bordaForte = Color(0xFF4A4A52);
  static const texto = Color(0xFFF5F2EA);
  static const textoSec = Color(0xFFB3AFA6);
  static const dourado = Color(0xFFD4A84B);
  static const douradoFundo = Color(0xFF2E2511);
  static const sobreDourado = Color(0xFF1A1204);
  static const erro = Color(0xFFF2706C);
  static const erroFundo = Color(0xFF3A1A1A);
  static const sucesso = Color(0xFF4CC38A);
  static const sucessoFundo = Color(0xFF11271D);
  static const info = Color(0xFF5AA9E6);
  static const infoFundo = Color(0xFF10222F);
}

class Estilos {
  static TextStyle titulo(double size, {Color cor = Cores.texto}) =>
      TextStyle(fontFamily: 'Bebas Neue', fontSize: size, height: 1.1, letterSpacing: 2 * size / 44, color: cor);

  // DM Sans é uma fonte variável: o eixo wght escolhe o peso.
  static TextStyle corpo(double size, {Color cor = Cores.texto, FontWeight peso = FontWeight.w400}) => TextStyle(
        fontFamily: 'DM Sans',
        fontSize: size,
        height: 1.45,
        color: cor,
        fontWeight: peso,
        fontVariations: [FontVariation('wght', peso.value.toDouble())],
      );
}

ThemeData temaApp() {
  final base = ThemeData(brightness: Brightness.dark, useMaterial3: true, fontFamily: 'DM Sans');
  return base.copyWith(
    scaffoldBackgroundColor: Cores.fundo,
    colorScheme: const ColorScheme.dark(
      primary: Cores.dourado,
      onPrimary: Cores.sobreDourado,
      surface: Cores.superficie,
      onSurface: Cores.texto,
      error: Cores.erro,
    ),
    appBarTheme: AppBarTheme(
      backgroundColor: Cores.fundo,
      surfaceTintColor: Colors.transparent,
      elevation: 0,
      centerTitle: false,
      titleTextStyle: Estilos.titulo(32),
      iconTheme: const IconThemeData(color: Cores.texto),
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: Cores.superficie,
      indicatorColor: Cores.douradoFundo,
      height: 80,
      labelTextStyle: WidgetStateProperty.resolveWith((s) => Estilos.corpo(12,
          cor: s.contains(WidgetState.selected) ? Cores.dourado : Cores.textoSec)),
      iconTheme: WidgetStateProperty.resolveWith((s) => IconThemeData(
          color: s.contains(WidgetState.selected) ? Cores.dourado : Cores.textoSec)),
    ),
    bottomSheetTheme: const BottomSheetThemeData(
      backgroundColor: Cores.superficie,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
    ),
    snackBarTheme: SnackBarThemeData(
      backgroundColor: Cores.erroFundo,
      behavior: SnackBarBehavior.floating,
      contentTextStyle: Estilos.corpo(14),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: Cores.erro),
      ),
    ),
  );
}
