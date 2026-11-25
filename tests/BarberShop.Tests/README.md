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

Os testes SQL Server exigem um banco descartável já criado e migrado, com nome começando por `BarberShopPr34Tests`; os testes não criam, apagam nem migram bancos. `SqlServerIntegrationTests` usa só a conexão administrativa (`BARBERSHOP_TEST_SQLSERVER`). `RestrictedSqlServerIntegrationTests` usa duas: a administrativa, para preparar e limpar os dados, e a do `barber_app_user`, com a qual sobem a API e a Web. O cenário da procedure remove os registros que cria, mesmo quando uma asserção falha; o cenário HTTP mantém os próprios dados no banco para conferência.

Na raiz da solução, crie o banco de teste, configure conexões diferentes para migrations e execução da aplicação e aplique as migrations somente com o login administrativo:

```powershell
$env:BARBERSHOP_TEST_SQLSERVER_ADMIN = 'Server=SEU_SERVIDOR;Database=BarberShopPr34Tests_REVISAO;User Id=sa;Password=SENHA_ADMIN;TrustServerCertificate=True;'
$env:BARBERSHOP_TEST_SQLSERVER = $env:BARBERSHOP_TEST_SQLSERVER_ADMIN
$env:BARBERSHOP_TEST_SQLSERVER_RESTRICTED = 'Server=SEU_SERVIDOR;Database=BarberShopPr34Tests_REVISAO;User Id=barber_app_user;Password=SENHA_RESTRITA;TrustServerCertificate=True;'
dotnet ef database update --project src/BarberShop.Core --startup-project src/BarberShop.Api --connection $env:BARBERSHOP_TEST_SQLSERVER_ADMIN
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --filter-class '*SqlServerIntegrationTests'
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --filter-class '*RestrictedSqlServerIntegrationTests'
```

O cenário da procedure exige SQL Server em UTC e a migration `20261123031715_AlinharFusoHorarioBrasiliaAgendamento`. Ele tenta criar um agendamento um minuto no passado (espera erro e nenhuma linha), depois um minuto no futuro (confere o `Id`, `Confirmado`, `DataHora` e `DataCriacao` em Brasília). Depois confere que remarcar para o passado é rejeitado e que um atendimento já passado pode ser atualizado (marcado como `Concluido`) sem mudar a data. Limpa seus registros em `finally`. Se o servidor não estiver em UTC (por exemplo, LocalDB no Brasil), o cenário é ignorado. O cenário HTTP verifica migrations, triggers ativas e índice; faz login e cria uma reserva sem enviar nome/telefone, com `201` e `Location`; rejeita sobreposição e data passada; remarca; nega alteração e cancelamento por outro cliente; cancela e consulta o histórico produzido pela trigger. Sem a variável, esses casos ficam explicitamente ignorados. Os demais testes continuam independentes de SQL Server.

`SqlServerIntegrationTests` cobre migrations, triggers e índice, além dos fluxos HTTP existentes. `RestrictedSqlServerIntegrationTests` exige que a segunda conexão use o login `barber_app_user`, verifica a identidade efetiva e os privilégios, executa cadastro, login e recuperação pela API, autenticação e recuperação pela Web, grava agendamentos e executa as procedures como usuário restrito. Seu `finally` remove os dados de teste via conexão administrativa. Sem as variáveis, esses casos são explicitamente ignorados. Os demais testes continuam independentes de SQL Server.

Por segurança, `RestrictedSqlServerIntegrationTests` só aceita por padrão bancos com prefixo `BarberShopPr34Tests`. Para executá-lo em outro banco, defina `BARBERSHOP_TEST_SQLSERVER_ALLOW_DATABASE` com o nome exato do banco (por exemplo, `BarbeariaJLMGG`) na sessão do teste. Essa autorização não roda migrations; aplique-as separadamente com a conexão administrativa. O teste cria registros temporários e tenta removê-los no `finally`; uma falha de processo ou conexão pode deixar resíduos. Não use essa opção para `SqlServerIntegrationTests`.

No Bash (por exemplo, no devcontainer), suba o SQL Server se necessário e crie primeiro o banco descartável com uma conta administrativa conectada ao `master`:

```sql
CREATE DATABASE BarberShopPr34Tests_Brasilia;
```

Use `db,1433` como servidor de dentro do devcontainer e `localhost,1433` quando executar no host. Depois configure a conexão sem colocar a senha no repositório, aplique as migrations e rode somente o cenário do fuso:

```bash
docker compose up -d db
export BARBERSHOP_TEST_SQLSERVER='Server=db,1433;Database=BarberShopPr34Tests_Brasilia;User Id=sa;Password=SUA_SENHA;TrustServerCertificate=True;'
dotnet ef database update --project src/BarberShop.Core --startup-project src/BarberShop.Api --connection "$BARBERSHOP_TEST_SQLSERVER"
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj -- --filter-method '*Stored_procedure_uses_Brasilia_time_when_sql_server_is_UTC'
```

Use uma senha apenas local e uma conta com permissão para inserir e excluir os registros temporários do teste. O teste não cria nem apaga o banco.

## Tela de recuperação e controllers Web

`PasswordRecoveryWebTests` confere a página e os limites de solicitação/expiração do código. `ControllerServiceTests` cobre a edição de usuários pelo serviço do Core e os campos permitidos no formulário administrativo. A rota sem chamador da Home e seus testes foram retirados; o cancelamento usado pela interface está em `Agendamentoes/DeleteApi`.

O JavaScript da recuperação tem testes com o runner nativo do Node.js, sem instalar pacotes:

```powershell
node --test tests/password-reset.test.cjs
```

Esses casos executam o script com DOM e transporte controlados: código informado, resposta de erro, falha de rede, reenvio, correção de e-mail, campos limpos e cliques repetidos. A entrega ao Mailpit e a apresentação da página no navegador são verificações separadas. O CI (`.github/workflows/ci.yml`) roda as suítes .NET e JavaScript no job `test`; o job `docker` só roda depois que `build` e `test` passam. No CI, o job `test` sobe um SQL Server 2022 (em UTC) como service, cria `BarberShopPr34Tests_CI`, aplica as migrations, cria o login `barber_app_user` com `db/sql/provision_barber_app_user.sh` e define as variáveis dos dois testes, então `SqlServerIntegrationTests` e `RestrictedSqlServerIntegrationTests` rodam em vez de serem ignorados.

O teste da procedure cobre o caminho SQL Server real para `sp_CriarAgendamento` e `trg_ValidaAgendamento`; os demais cenários SQLite continuam cobrindo o caminho EF da aplicação. O SQL de produção continua versionado nas migrations e nos scripts de `db/sql/`. Os avisos NuGet da biblioteca de scaffolding Web e xUnit1051 existentes também continuam fora desta limpeza. `RestrictedSqlServerIntegrationTests` também executa as procedures como `barber_app_user`.

Fontes de configuração: [testes de integração ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [testes com SQLite](https://learn.microsoft.com/en-us/ef/core/testing/testing-without-the-database), [limites dos provedores de teste](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy).
