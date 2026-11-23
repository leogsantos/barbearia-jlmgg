# Guia do backend

A Web e a API usam os serviços de `BarberShop.Core`: o site mantém MVC/Razor e cookie, enquanto a API recebe JSON e devolve JWT no login. O Core concentra autenticação e agendamentos, usando EF Core diretamente. Não há um repositório personalizado.

## Regras implementadas

- **Contas:** o cadastro público cria Cliente e protege a senha com `PasswordHasher<Usuario>`. Contas antigas com senha em texto são convertidas somente após login correto; isso não converte toda a base.
- **Recuperação:** código por e-mail, com seis dígitos, validade de 15 minutos, uso único e cinco tentativas. Há limite de solicitações por conta. A resposta pública não confirma se o e-mail existe.
- **Sessões:** JWT valida assinatura, emissor, público e vencimento. JWT e cookie também conferem conta ativa, perfil e marcador da credencial; redefinir a senha invalida sessões anteriores.
- **Agenda:** exige referências ativas e data futura. O preço vem do serviço cadastrado; `null` significa “a consultar”. O cliente não escolhe dono, preço ou status.
- **Disponibilidade:** considera a duração completa, permitindo que uma reserva comece quando outra termina. Cancelar preserva o registro e libera o intervalo no serviço. Reservas canceladas ou concluídas não podem ser editadas.
- **Permissões:** clientes acessam os próprios agendamentos; a gestão exige Admin. A exclusão de usuário com histórico retorna 409 e permite preservar os registros pela desativação da conta.

O serviço usa transação e bloqueio por barbeiro no SQL Server. O mapeamento desativa o `OUTPUT` direto de EF na tabela Agendamento, para permitir gravações com as triggers existentes. Os testes com SQLite verificam regras funcionais; o cenário SQL Server separado executa as triggers reais.

## Configuração local

Use SDK .NET 10, SQL Server acessível e SMTP para testar a recuperação. O ambiente Docker do grupo inclui SQL Server e Mailpit; consulte o [setup do projeto](../README.md) e [.env.example](../.env.example).

Defina as configurações antes de iniciar os processos:

| Configuração | Uso |
|---|---|
| `ConnectionStrings__DefaultConnection` | Migrations e seed, com permissão de criar e alterar o schema |
| `ConnectionStrings__RestrictedConnection` | Consultas e gravações Web/API; o usuário e as permissões precisam existir no SQL Server |
| `Jwt__Key` | Chave aleatória com pelo menos 32 bytes, fora do Git |
| `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpirationMinutes` | Emissor, público e validade do token; padrões no appsettings da API |
| `AdminSettings__Email`, `AdminSettings__Password` | Conta Admin criada pelo seed; a senha precisa ser configurada |
| `BARBER_APP_PASSWORD` | Senha externa do login SQL `barber_app_user`; usada pelo provisionamento Compose |
| `Smtp__Host`, `Smtp__Porta`, `Smtp__Remetente`, `Smtp__HabilitarSsl` | Transporte de e-mail; Mailpit local usa `localhost:1025`, sem TLS |

`RestrictedConnection` é obrigatória e deve usar `barber_app_user`; a API e a Web não fazem fallback para `DefaultConnection`. A API usa `DefaultConnection` apenas para migrations e seed em Development. A Web não recebe a conexão administrativa. Dentro do devcontainer, os nomes de serviço são `db` para SQL Server e `mail` para SMTP.

`dotnet run` não carrega `.env` automaticamente. Exporte as variáveis no terminal ou use user-secrets; o exemplo de importação está em `.env.example`. Os dois processos precisam receber suas configurações. A seção usada pelo JWT é `Jwt`, como em `Jwt__Key`.

Em Development, a API executa `DbInitializer` com `DefaultConnection` quando `Database__ApplyMigrations` está habilitado, cujo padrão é `true`. A conta precisa de permissões administrativas para aplicar migrations e seed. O processo de API usa `RestrictedConnection` para as requisições. O seed insere categorias e barbeiros ausentes, ajusta o catálogo e cria o Admin ausente; não redefine a senha de uma conta Admin existente. Use um banco de desenvolvimento escolhido pelo grupo: a inicialização modifica schema e dados.

O Compose provisiona o login SQL a partir de `BARBER_APP_PASSWORD`, sem senha embutida no script ou na migration. Configure essa variável no `.env` e execute `docker compose --profile provision up -d db-provision` antes de iniciar `dotnet run` no devcontainer; no perfil `deploy`, o serviço de provisionamento é pré-requisito da API. A migration `ProvisionarBarberAppRole`, executada pela conexão administrativa, mapeia o login no banco, associa-o à role `barber_app_role` e concede apenas `SELECT`, `INSERT` e `UPDATE` nas tabelas operacionais, `SELECT` no histórico e `EXECUTE` nas procedures de agendamento. Exclusões administrativas de usuário, barbeiro e serviço são desativação lógica para não exigir `DELETE`.

O teste ponta a ponta `RestrictedSqlServerIntegrationTests` foi executado com sucesso em SQL Server local nos bancos `BarberShopPr34Tests` e `BarbeariaJLMGG`; confira o [registro e os passos de validação](../tests/BarberShop.Tests/README.md). Essa validação cobre o login restrito e os fluxos do teste, não uma implantação em produção.

```powershell
dotnet restore barbearia-jlmgg.slnx
dotnet tool restore
dotnet run --project src/BarberShop.Api
```

Em outro terminal configurado, execute `dotnet run --project src/BarberShop.Web`. Os perfis locais usam API em `http://localhost:5174` e Web em `http://localhost:5173`. A API expõe `/health` e, em Development, `/swagger` com autenticação Bearer. O Mailpit oferece a caixa de entrada em `http://localhost:8025`.

## Chamadas da API

| Operação | Rotas implementadas |
|---|---|
| Contas | `POST /api/auth/cadastro`, `POST /api/auth/login`, `POST /api/auth/esqueci-senha`, `POST /api/auth/redefinir-senha` |
| Agenda | `GET /api/agendamentos/meus`, `GET /api/agendamentos/{id}`, `POST /api/agendamentos`, `PUT /api/agendamentos/{id}` |
| Cancelamento | `POST /api/agendamentos/{id}/cancelar` — 204, inclusive na repetição |
| Administração | `POST /api/admin/servicos`, `POST /api/admin/barbeiros` — somente Admin |

O login recebe `email` e `senha` e devolve `token`, `expiraEm` e dados públicos do usuário. Nas chamadas protegidas, envie `Authorization: Bearer <token>`.

Criação e edição usam o mesmo pedido:

```json
{
  "servicoId": 1,
  "barbeiroId": 1,
  "dataHora": "2026-11-20T14:00:00",
  "observacoes": null
}
```

Atualize a data e os IDs antes de testar. No POST, nome/telefone omitidos vêm do cadastro do usuário autenticado. No PUT, cada contato omitido mantém o valor já gravado na reserva, mesmo se o perfil mudou ou um Admin fez a alteração. Contatos enviados explicitamente substituem os campos correspondentes. `dataHora` é hora local de São Paulo, sem `Z` ou offset. A API rejeita campos JSON desconhecidos. Erros seguem `{ "erro": "mensagem" }`, com 400 para validação, 401 para autenticação, 403 para permissão, 404 para recurso ausente e 409 para conflito. A redefinição exige `email`, `codigo` recebido e `novaSenha`.

## Testes e integração

O [guia dos testes](../tests/BarberShop.Tests/README.md) explica a execução com SQLite isolado, sem exigir SQL Server ou Mailpit. Os registros de [22/10](evidencias/testes.md) e [30/10](evidencias/login-2026-10-30.md) documentam execuções anteriores; não comprovam a integração atual com todas as mudanças da main.

O [guia do contrato](api.md) aponta para o Swagger como referência das rotas, DTOs e respostas, conforme a decisão da issue #6. A tela de recuperação solicita o e-mail real e envia o código junto com a nova senha; só mostra sucesso após a confirmação do servidor. A etapa intermediária confere o formato de seis dígitos, e o Core valida o valor, a validade e o uso único ao salvar. “Alterar e-mail” encerra o pedido da tela, limpa código/senhas e volta ao primeiro passo; o endereço corrigido só passa a valer após um novo envio.

O banco conserva as migrations anteriores de recuperação por compatibilidade. A migration `ProvisionarBarberAppRole` configura a role de runtime. A migration `CriarProcedureAgendamentosPorBarbeiro` cria `sp_AgendamentosPorBarbeiro`, e seu `Down` a remove; `sp_CriarAgendamento` mantém sua definição na migration de fuso. A API e a Web não chamam diretamente `sp_AgendamentosPorBarbeiro`; ela é mantida como objeto SQL do banco e coberta pelo teste de integração restrito. O login de servidor é criado separadamente pelo script do Compose.

Os textos acadêmicos de Guilherme estão separados em [etapa 4](textos/etapa-4.md) e [etapa 6](textos/etapa-6.md). Este guia descreve a implementação e não declara todas as issues ou a revisão do PR concluídas.
