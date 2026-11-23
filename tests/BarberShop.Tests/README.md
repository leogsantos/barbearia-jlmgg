# Testes do backend

Os testes exercitam requisições HTTP reais da aplicação pelo `WebApplicationFactory`, usando JWT real, banco SQLite em memória, relógio controlável e envio de e-mail capturado em memória. Cada teste cria seu próprio host e dados; não usa o seed de desenvolvimento nem depende de SQL Server, Mailpit ou outro servidor.

O fluxo HTTP principal usa o servidor de teste em memória. `LiveServerReviewTests` acrescenta um servidor Kestrel em loopback, com porta escolhida pelo sistema, e outro `HttpClient` que passa pela conexão TCP real. Verifica saúde, rejeição de acesso anônimo, login e criação/consulta de reserva, mantendo SQLite e captura de e-mail isolados.

Cobertura: autenticação e validação JWT, autorização administrativa, cadastro com hash, recuperação de senha, propriedade dos agendamentos, validação de referências/atividade/datas, preço calculado no servidor, conflitos por duração, edição e cancelamento com histórico. `ApiIntegrationContractTests` também confere os catálogos públicos e o documento Swagger integrado das issues #22/#24, sem alterar essas implementações.

Os arquivos `AuthReviewTests`, `AppointmentReviewTests` e `ApiReviewTests` cobrem as correções da revisão: redefinição durante conversão/rehash de senha, mudança de e-mail durante emissão, consumo concorrente de código, exclusão de conta com histórico, estados da listagem Web e validação decimal em pt-BR/en-US. As intercalações de recuperação são controladas por implementações de teste do hasher; não são uma simulação de carga nem uma prova de bloqueios do SQL Server. `DesignTimeReviewTests` confere os parâmetros recebidos pela fábrica do EF sem abrir conexão.

Após restaurar as dependências, executar a partir da raiz da solução, onde `global.json` seleciona o SDK .NET 10 e o runner Microsoft.Testing.Platform:

```powershell
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --no-restore --results-directory TestResults -- --report-trx --report-trx-filename backend.trx
```

O relatório TRX é fornecido pelo pacote `Microsoft.Testing.Extensions.TrxReport`. A sintaxe MTP usa `--project` e `--report-trx`; `--logger` é uma opção do runner VSTest. O pacote nativo SQLite tem uma referência direta à versão corrigida, sem mudar a API do provedor EF.

Use o comando acima na raiz da solução. Nesta configuração, executar apenas `dotnet test` dentro da pasta de testes pode terminar com código 5 (nenhum teste selecionado).

SQLite valida os fluxos relacionais portáveis. Estes testes não demonstram o funcionamento de migrações, collation, bloqueios ou concorrência em SQL Server; essa verificação precisa usar o provedor real. O teste de sobreposição é sequencial e não é apresentado como prova de duas requisições concorrentes.

## Integração com SQL Server

Os testes SQL Server exigem um banco já criado e migrado. Por padrão, o nome precisa começar com `BarberShopPr34Tests`; os testes não criam, apagam ou migram bancos. A migration `CriarProcedureAgendamentosPorBarbeiro` cria a procedure `sp_AgendamentosPorBarbeiro` com `CREATE OR ALTER` e a remove no `Down`. `RestrictedSqlServerIntegrationTests` verifica que a migration foi aplicada e executa a procedure com um barbeiro/data de teste, conferindo que o agendamento criado é retornado. O teste tenta remover os registros que cria com a conexão administrativa no `finally`; a execução anterior `SqlServerIntegrationTests` mantém seus dados para conferência.

Na raiz da solução, crie o banco de teste, configure conexões diferentes para migrations e execução da aplicação e aplique as migrations somente com o login administrativo:

```powershell
$env:BARBERSHOP_TEST_SQLSERVER_ADMIN = 'Server=SEU_SERVIDOR;Database=BarberShopPr34Tests_REVISAO;User Id=sa;Password=SENHA_ADMIN;TrustServerCertificate=True;'
$env:BARBERSHOP_TEST_SQLSERVER_RESTRICTED = 'Server=SEU_SERVIDOR;Database=BarberShopPr34Tests_REVISAO;User Id=barber_app_user;Password=SENHA_RESTRITA;TrustServerCertificate=True;'
dotnet ef database update --project src/BarberShop.Core --startup-project src/BarberShop.Api --connection $env:BARBERSHOP_TEST_SQLSERVER_ADMIN
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --filter-class '*SqlServerIntegrationTests'
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --filter-class '*RestrictedSqlServerIntegrationTests'
```

`SqlServerIntegrationTests` cobre migrations, triggers e índice, além dos fluxos HTTP existentes. `RestrictedSqlServerIntegrationTests` exige que a segunda conexão seja exatamente `barber_app_user`, verifica a identidade efetiva e os privilégios, executa cadastro, login e recuperação pela API, autenticação e recuperação pela Web, grava agendamentos e executa as procedures como usuário restrito. Seu `finally` remove os dados de teste via conexão administrativa. Sem as variáveis, esses casos são explicitamente ignorados. Os demais testes continuam independentes de SQL Server.

Por segurança, `RestrictedSqlServerIntegrationTests` só aceita por padrão bancos com prefixo `BarberShopPr34Tests`. Para executá-lo em outro banco, defina `BARBERSHOP_TEST_SQLSERVER_ALLOW_DATABASE` com o nome exato do banco (por exemplo, `BarbeariaJLMGG`) na sessão do teste. Essa autorização não roda migrations; aplique-as separadamente com a conexão administrativa. O teste cria registros temporários e tenta removê-los no `finally`; uma falha de processo ou conexão pode deixar resíduos. Não use essa opção para `SqlServerIntegrationTests`.

**Validação realizada em 23/11/2026:** `RestrictedSqlServerIntegrationTests` passou primeiro no banco descartável `BarberShopPr34Tests` e, após aplicar as migrations com a conexão administrativa, também no banco principal `BarbeariaJLMGG`. A execução no banco principal validou a identidade e permissões de `barber_app_user`, os fluxos de autenticação e recuperação na API e Web, agendamentos e procedures; também verificou que `sp_CriarAgendamento` retorna o ID, grava `Status = 'Confirmado'` e usa horário de Brasília em `DataCriacao`. A migration `PreservarConfirmadoEFusoBrtNaProcedure` foi aplicada antes dessa execução. Cada execução reportou 1 aprovado, 0 falhas e 0 ignorados. `SqlServerIntegrationTests` não foi executado nessa validação.

## Tela de recuperação e controllers Web

`PasswordRecoveryWebTests` confere a página e os limites de solicitação/expiração do código. `ControllerServiceTests` cobre a edição de usuários pelo serviço do Core e os campos permitidos no formulário administrativo. A rota sem chamador da Home e seus testes foram retirados; o cancelamento usado pela interface está em `Agendamentoes/DeleteApi`.

O JavaScript da recuperação tem testes com o runner nativo do Node.js, sem instalar pacotes:

```powershell
node --test tests/password-reset.test.cjs
```

Esses casos executam o script com DOM e transporte controlados: código informado, resposta de erro, falha de rede, reenvio, correção de e-mail, campos limpos e cliques repetidos. A entrega ao Mailpit e a apresentação da página no navegador são verificações separadas. O CI (`.github/workflows/ci.yml`) roda as suítes .NET e JavaScript no job `test`; o job `docker` só roda depois que `build` e `test` passam. No CI, o job `test` sobe um SQL Server 2022 (em UTC) como service, cria `BarberShopPr34Tests_CI`, aplica as migrations e define `BARBERSHOP_TEST_SQLSERVER`, então `SqlServerIntegrationTests` roda em vez de ser ignorado.

O cenário `SqlServerIntegrationTests` cobre o caminho EF da aplicação. O cenário separado `RestrictedSqlServerIntegrationTests` também chama as procedures como `barber_app_user` e verifica que `sp_CriarAgendamento` retorna o ID, grava `Confirmado` e usa horário de Brasília em `DataCriacao`. Ele não substitui testes específicos para todas as regras da trigger nem para reutilização de horário cancelado. Os avisos NuGet da biblioteca de scaffolding Web e xUnit1051 existentes também continuam fora desta limpeza.

Fontes de configuração: [testes de integração ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [testes com SQLite](https://learn.microsoft.com/en-us/ef/core/testing/testing-without-the-database), [limites dos provedores de teste](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy).
