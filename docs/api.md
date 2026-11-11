# Contrato da API — BarberShop

Contrato (issue #6), alinhado ao código real da API na `main`. Quando o Swagger estiver funcionando (#24), ele passa a ser a referência e este arquivo ganha só um link para ele.

- Base em desenvolvimento: `http://localhost:5174` (emulador Android: `http://10.0.2.2:5174`)
- Formato: JSON, `Content-Type: application/json`, campos em `camelCase`
- Datas: ISO 8601 **sem fuso**, horário de Brasília (ex: `2026-11-10T14:00:00`)
- Autenticação: `Authorization: Bearer <token>` (JWT, #8). Token vale 1 hora.

## Quem pode usar
| Perfil | Significa |
|---|---|
| Qualquer um | Sem login |
| Cliente logado | Token válido de usuário `Cliente` ou `Admin` |
| Admin | Token com `TipoUsuario = Admin` |

## Formato único de erro
Toda resposta de erro tem este corpo:

```json
{ "erro": "Horário indisponível" }
```

| Status | Quando |
|---|---|
| 400 | Dado inválido ou faltando |
| 401 | Sem token, token inválido/expirado, ou e-mail/senha errados |
| 403 | Logado, mas sem permissão |
| 404 | Recurso não existe (ou não é do usuário) |
| 409 | Conflito (horário ocupado, e-mail já cadastrado) |

## Regras gerais
- A API devolve só os campos documentados aqui, nunca a entidade do banco (a senha nunca sai).
- `status` e `valorTotal` do agendamento são definidos pelo servidor. Se o app enviar, são ignorados.
- `preco` / `valorTotal` `null` = "A consultar".
- `status` do agendamento: `Confirmado`, `Cancelado` ou `Concluido`.
- Um usuário só enxerga e altera os **próprios** agendamentos. Agendamento de outra pessoa responde `404`.

---

## Autenticação

### POST /api/auth/login
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | `{ "email": "ana@exemplo.com", "senha": "segredo123" }` |
| Sucesso | `200` `{ "token": "eyJ...", "expiraEm": "2026-11-10T15:00:00", "usuario": { "usuarioId": 3, "nome": "Ana", "email": "ana@exemplo.com", "tipoUsuario": "Cliente", "telefone": "11999990000" } }` |
| Erro | `400` campos faltando · `401` `{ "erro": "E-mail ou senha inválidos" }` (mesma mensagem para e-mail inexistente e senha errada) |

### POST /api/auth/cadastro
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | `{ "nome": "Ana", "email": "ana@exemplo.com", "telefone": "11999990000", "senha": "segredo123" }` |
| Sucesso | `201` `{ "usuarioId": 3, "nome": "Ana", "email": "ana@exemplo.com", "tipoUsuario": "Cliente", "telefone": "11999990000" }` |
| Erro | `400` dado inválido · `409` `{ "erro": "E-mail já cadastrado" }` |

O perfil é sempre `Cliente`. A API **não** aceita `tipo` vindo do app. O app faz `POST /api/auth/login` em seguida para obter o token.

### POST /api/auth/esqueci-senha
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | `{ "email": "ana@exemplo.com" }` |
| Sucesso | `200` `{ "mensagem": "Se esse e-mail existir, enviamos um código" }` — **sempre igual**, exista o e-mail ou não |
| Erro | `400` e-mail em formato inválido |

O código chega por e-mail, vale 15 minutos e só pode ser usado uma vez (#9). Em desenvolvimento o e-mail cai no Mailpit (`http://localhost:8025`).

### POST /api/auth/redefinir-senha
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | `{ "email": "ana@exemplo.com", "codigo": "483920", "novaSenha": "outrasenha456" }` |
| Sucesso | `200` `{ "mensagem": "Senha alterada" }` |
| Erro | `400` `{ "erro": "Código inválido ou expirado" }` |

---

## Catálogo (leitura)

### GET /api/categorias
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | nada |
| Sucesso | `200` `[ { "id": 1, "nome": "Cabelo", "icone": "ti-scissors" } ]` (só categorias ativas; `icone` pode ser `null`) |

### GET /api/servicos
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | opcional: `?categoriaId=1` |
| Sucesso | `200` `[ { "id": 5, "nome": "Corte masculino", "categoriaId": 1, "categoria": "Cabelo", "preco": 45.00, "duracaoMinutos": 30 } ]` (só serviços ativos; `preco` `null` = "A consultar") |

### GET /api/barbeiros
| Campo | Valor |
|---|---|
| Quem pode usar | Qualquer um |
| Enviar | nada |
| Sucesso | `200` `[ { "id": 2, "nome": "João Vitor", "iniciais": "JV" } ]` (só barbeiros ativos; telefone e e-mail não são expostos) |

## Administração do catálogo (somente Admin)

Todas as operações abaixo exigem `Authorization: Bearer {token}` com usuário cujo perfil seja `Admin`.

### POST /api/barbeiros · PUT /api/barbeiros/{id} · DELETE /api/barbeiros/{id}
| Campo | Valor |
|---|---|
| Enviar | `{ "nome": "João Vitor", "iniciais": "JV", "telefone": "11999990000", "email": "joao@barbearia.com" }` |
| Sucesso | `201` na criação; `200` na atualização; `204` na exclusão |
| Regras | A exclusão é lógica: o barbeiro fica inativo |

### POST /api/categorias · PUT /api/categorias/{id} · DELETE /api/categorias/{id}
| Campo | Valor |
|---|---|
| Enviar | `{ "nome": "Cabelo", "icone": "ti-scissors" }` |
| Sucesso | `201` na criação; `200` na atualização; `204` na exclusão |
| Regras | `icone` é opcional; a exclusão é lógica |

### POST /api/servicos · PUT /api/servicos/{id} · DELETE /api/servicos/{id}
| Campo | Valor |
|---|---|
| Enviar | `{ "nome": "Corte masculino", "categoriaId": 1, "preco": 45.00, "duracaoMinutos": 30 }` |
| Sucesso | `201` na criação; `200` na atualização; `204` na exclusão |
| Regras | `preco` pode ser `null`; a categoria deve existir e estar ativa; duração entre 1 e 1440 minutos; a exclusão é lógica |

---

## Agendamentos

Objeto devolvido (`Agendamento`):

```json
{
  "agendamentoId": 10,
  "usuarioId": 3,
  "servicoId": 5,
  "servico": "Corte masculino",
  "barbeiroId": 2,
  "barbeiro": "João Vitor",
  "dataHora": "2026-11-10T14:00:00",
  "status": "Confirmado",
  "valorTotal": 45.00,
  "nomeCliente": "Ana",
  "telefoneCliente": "11999990000",
  "observacoes": null
}
```

### POST /api/agendamentos
| Campo | Valor |
|---|---|
| Quem pode usar | Cliente logado |
| Enviar | `{ "servicoId": 5, "barbeiroId": 2, "dataHora": "2026-11-10T14:00:00", "nomeCliente": "Ana", "telefoneCliente": "11999990000", "observacoes": "Degradê" }` (`observacoes` opcional) |
| Sucesso | `201` com o `Agendamento` criado (`Location: /api/agendamentos/10`) |
| Erro | `400` dado inválido ou `dataHora` no passado · `404` serviço/barbeiro inexistente ou inativo · `409` `{ "erro": "Horário indisponível" }` |

`nomeCliente` e `telefoneCliente` são obrigatórios. O app usa o nome e o telefone devolvidos no login.

### GET /api/agendamentos/meus
| Campo | Valor |
|---|---|
| Quem pode usar | Cliente logado |
| Enviar | nada |
| Sucesso | `200` lista de `Agendamento` do usuário logado, do mais recente para o mais antigo |

### PUT /api/agendamentos/{id}
| Campo | Valor |
|---|---|
| Quem pode usar | Cliente logado (dono do agendamento) |
| Enviar | `{ "servicoId": 5, "barbeiroId": 2, "dataHora": "2026-11-11T10:00:00", "nomeCliente": "Ana", "telefoneCliente": "11999990000", "observacoes": null }` |
| Sucesso | `200` com o `Agendamento` atualizado |
| Erro | `400` dado inválido ou agendamento já `Cancelado`/`Concluido` · `404` não existe ou não é seu · `409` `{ "erro": "Horário indisponível" }` |

### POST /api/agendamentos/{id}/cancelar
| Campo | Valor |
|---|---|
| Quem pode usar | Cliente logado (dono do agendamento) |
| Enviar | nada |
| Sucesso | `204` sem corpo (repetir o cancelamento também responde `204`). O app busca o agendamento em `GET /api/agendamentos/{id}` para ver o status novo |
| Erro | `404` não existe ou não é seu  |

---

## Pontos para revisão do grupo
Decisões propostas por quem escreveu o contrato; Guilherme (API) e Leo (app) confirmam antes de fechar a #6.

1. **Horário livre** = mesmo `barbeiroId` + mesmo `dataHora` (igualdade exata). Agendamentos `Cancelado` não bloqueiam o horário. Sobreposição por `duracaoMinutos` fica fora do escopo.
2. **Nome/telefone do cliente** vêm do cadastro do usuário (o model `Agendamento` exige os dois).
3. **Cadastro** responde `409` se o e-mail já existe (inevitável no cadastro); o "esqueci a senha" é que nunca revela se o e-mail existe.
4. **Fora do contrato do app:** CRUD de serviços/barbeiros/usuários (só Admin, pelo site). Se o app precisar de algum, entra aqui.
5. **Opcional, não está nas issues:** `GET /api/barbeiros/{id}/horarios-ocupados?data=2026-11-10` devolvendo `["09:00","14:00"]`, para o app desabilitar horários ocupados em vez de só receber `409`. Entra só se o Guilherme topar.
