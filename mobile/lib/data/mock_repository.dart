import '../models.dart';
import 'repository.dart';

bool mesmoDia(DateTime a, DateTime b) => a.year == b.year && a.month == b.month && a.day == b.day;

/// Dados de exemplo no formato do contrato, para desenvolver as telas sem a API.
class MockRepository implements BarbershopRepository {
  /// Liga para forçar as telas de erro (testes e demonstração).
  bool simularErro = false;

  /// Zera as esperas simuladas (testes).
  Duration Function(int ms) esperar = (ms) => Duration(milliseconds: ms);

  static const _categorias = [
    Categoria(id: 1, nome: 'Corte', icone: 'ti-scissors'),
    Categoria(id: 2, nome: 'Combos'),
    Categoria(id: 3, nome: 'Serviços'),
    Categoria(id: 4, nome: 'Químicas'),
  ];

  static const _servicosPadrao = [
    Servico(id: 1, nome: 'Degradê', categoriaId: 1, categoria: 'Corte', preco: 45, duracaoMinutos: 45),
    Servico(id: 2, nome: 'Social', categoriaId: 1, categoria: 'Corte', preco: 40, duracaoMinutos: 40),
    Servico(id: 3, nome: 'Infantil', categoriaId: 1, categoria: 'Corte', preco: 30, duracaoMinutos: 30),
    Servico(id: 4, nome: 'Corte + Barba', categoriaId: 2, categoria: 'Combos', preco: 70, duracaoMinutos: 60),
    Servico(id: 5, nome: 'Barba Completa', categoriaId: 3, categoria: 'Serviços', preco: 35, duracaoMinutos: 30),
    Servico(id: 6, nome: 'Progressiva', categoriaId: 4, categoria: 'Químicas', preco: null, duracaoMinutos: 90),
  ];

  static const _barbeirosPadrao = [
    Barbeiro(id: 1, nome: 'Rafael Costa', iniciais: 'RC'),
    Barbeiro(id: 2, nome: 'Thiago Almeida', iniciais: 'TA'),
    Barbeiro(id: 3, nome: 'Marcos Oliveira', iniciais: 'MO'),
    Barbeiro(id: 4, nome: 'Diego Ferreira', iniciais: 'DF'),
  ];

  /// Catálogo usado nas operações de exemplo. A API real (HttpRepository) substitui estas listas.
  List<Servico> catalogoServicos = _servicosPadrao;
  List<Barbeiro> catalogoBarbeiros = _barbeirosPadrao;

  int _proximoId = 5;
  late final List<Agendamento> _agendamentos = _iniciais();

  List<Agendamento> _iniciais() {
    final hoje = DateTime.now();
    DateTime dia(int dias, int h, int m) => DateTime(hoje.year, hoje.month, hoje.day + dias, h, m);
    return [
      _montar(1, 4, 1, dia(2, 14, 30), 'Confirmado', padrao: true),
      _montar(2, 1, 2, dia(7, 10, 0), 'Confirmado', padrao: true),
      _montar(3, 2, 3, dia(-10, 16, 0), 'Concluido', padrao: true),
      _montar(4, 5, 1, dia(-20, 11, 30), 'Cancelado', padrao: true),
    ];
  }

  Future<T> _api<T>(T Function() corpo, {int ms = 600}) async {
    await Future.delayed(esperar(ms));
    if (simularErro) throw const ApiException('Servidor indisponível');
    return corpo();
  }

  @override
  void sair() {}

  @override
  Future<Usuario> login(String email, String senha) => _api(() {
        if (email.trim().isEmpty || senha.length < 4) {
          throw const ApiException('E-mail ou senha incorretos. Confira os dados e tente de novo.');
        }
        return Usuario(id: 1, nome: 'Carlos Mendes', email: email.trim(), tipo: 'Cliente', telefone: '(11) 98765-4321');
      });

  @override
  Future<void> cadastrar({required String nome, required String email, required String telefone, required String senha}) =>
      _api(() {
        if (email.trim().toLowerCase() == 'existe@email.com') throw const ApiException('E-mail já cadastrado');
      });

  @override
  Future<void> esqueciSenha(String email) => _api(() {});

  @override
  Future<void> redefinirSenha({required String email, required String codigo, required String novaSenha}) =>
      _api(() {
        if (codigo != '123456') throw const ApiException('Código inválido ou expirado');
      });

  @override
  Future<List<Categoria>> categorias() => _api(() => _categorias);

  @override
  Future<List<Servico>> servicos() => _api(() => catalogoServicos);

  @override
  Future<List<Barbeiro>> barbeiros() => _api(() => catalogoBarbeiros);

  @override
  Future<Set<String>> horariosOcupados(int barbeiroId, DateTime dia) => _api(() => {
        for (final a in _agendamentos)
          if (a.barbeiroId == barbeiroId && a.confirmado && mesmoDia(a.dataHora, dia)) _hhmm(a.dataHora),
        if (dia.day % 3 == 0) '09:30',
      }, ms: 300);

  @override
  Future<List<Agendamento>> meusAgendamentos() =>
      _api(() => List.of(_agendamentos)..sort((a, b) => b.dataHora.compareTo(a.dataHora)));

  // `padrao`: os agendamentos iniciais sempre usam o catálogo de exemplo, mesmo com o da API carregado.
  Agendamento _montar(int id, int servicoId, int barbeiroId, DateTime dataHora, String status, {bool padrao = false}) {
    final sv = (padrao ? _servicosPadrao : catalogoServicos).firstWhere((s) => s.id == servicoId);
    final br = (padrao ? _barbeirosPadrao : catalogoBarbeiros).firstWhere((b) => b.id == barbeiroId);
    return Agendamento(
        id: id, servicoId: servicoId, servico: sv.nome, barbeiroId: barbeiroId, barbeiro: br.nome,
        dataHora: dataHora, status: status, valorTotal: sv.preco);
  }

  void _garantirLivre(int barbeiroId, DateTime dataHora, {int? ignorarId}) {
    final ocupado = _agendamentos.any((a) =>
        a.id != ignorarId && a.confirmado && a.barbeiroId == barbeiroId && a.dataHora == dataHora);
    if (ocupado) throw const ApiException('Horário indisponível');
  }

  @override
  Future<Agendamento> criarAgendamento({required int servicoId, required int barbeiroId, required DateTime dataHora}) =>
      _api(() {
        _garantirLivre(barbeiroId, dataHora);
        final novo = _montar(_proximoId++, servicoId, barbeiroId, dataHora, 'Confirmado');
        _agendamentos.add(novo);
        return novo;
      });

  @override
  Future<Agendamento> alterarAgendamento(int id, {required int servicoId, required int barbeiroId, required DateTime dataHora}) =>
      _api(() {
        _garantirLivre(barbeiroId, dataHora, ignorarId: id);
        final i = _agendamentos.indexWhere((a) => a.id == id);
        return _agendamentos[i] = _montar(id, servicoId, barbeiroId, dataHora, 'Confirmado');
      });

  @override
  Future<Agendamento> cancelarAgendamento(int id) => _api(() {
        final i = _agendamentos.indexWhere((a) => a.id == id);
        return _agendamentos[i] = _agendamentos[i].copyWith(status: 'Cancelado');
      });

  static String _hhmm(DateTime d) =>
      '${d.hour.toString().padLeft(2, '0')}:${d.minute.toString().padLeft(2, '0')}';
}
