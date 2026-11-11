// Modelos no formato do contrato (docs/api.md). `fromJson` já serve para a API real.

class Categoria {
  final int id;
  final String nome;
  final String? icone;
  const Categoria({required this.id, required this.nome, this.icone});

  factory Categoria.fromJson(Map<String, dynamic> j) =>
      Categoria(id: j['id'], nome: j['nome'], icone: j['icone']);
}

class Servico {
  final int id;
  final String nome;
  final int categoriaId;
  final String categoria;
  final double? preco; // null = "A consultar"
  final int duracaoMinutos;
  const Servico({
    required this.id,
    required this.nome,
    required this.categoriaId,
    required this.categoria,
    required this.preco,
    required this.duracaoMinutos,
  });

  factory Servico.fromJson(Map<String, dynamic> j) => Servico(
        id: j['id'],
        nome: j['nome'],
        categoriaId: j['categoriaId'],
        categoria: j['categoria'],
        preco: (j['preco'] as num?)?.toDouble(),
        duracaoMinutos: j['duracaoMinutos'],
      );
}

class Barbeiro {
  final int id;
  final String nome;
  final String iniciais;
  const Barbeiro({required this.id, required this.nome, required this.iniciais});

  factory Barbeiro.fromJson(Map<String, dynamic> j) =>
      Barbeiro(id: j['id'], nome: j['nome'], iniciais: j['iniciais']);
}

class Usuario {
  final int id;
  final String nome;
  final String email;
  final String tipo;
  final String? telefone;
  const Usuario({required this.id, required this.nome, required this.email, required this.tipo, this.telefone});

  factory Usuario.fromJson(Map<String, dynamic> j) => Usuario(
      id: j['usuarioId'], nome: j['nome'], email: j['email'], tipo: j['tipoUsuario'], telefone: j['telefone']);
}

class Agendamento {
  final int id;
  final int servicoId;
  final String servico;
  final int barbeiroId;
  final String barbeiro;
  final DateTime dataHora;
  final String status; // Confirmado, Cancelado, Concluido
  final double? valorTotal;
  final String? observacoes;
  const Agendamento({
    required this.id,
    required this.servicoId,
    required this.servico,
    required this.barbeiroId,
    required this.barbeiro,
    required this.dataHora,
    required this.status,
    required this.valorTotal,
    this.observacoes,
  });

  bool get confirmado => status == 'Confirmado';

  factory Agendamento.fromJson(Map<String, dynamic> j) => Agendamento(
        id: j['agendamentoId'],
        servicoId: j['servicoId'],
        servico: j['servico'],
        barbeiroId: j['barbeiroId'],
        barbeiro: j['barbeiro'],
        dataHora: DateTime.parse(j['dataHora']),
        status: j['status'],
        valorTotal: (j['valorTotal'] as num?)?.toDouble(),
        observacoes: j['observacoes'],
      );

  Agendamento copyWith({String? status}) => Agendamento(
        id: id,
        servicoId: servicoId,
        servico: servico,
        barbeiroId: barbeiroId,
        barbeiro: barbeiro,
        dataHora: dataHora,
        status: status ?? this.status,
        valorTotal: valorTotal,
        observacoes: observacoes,
      );
}
