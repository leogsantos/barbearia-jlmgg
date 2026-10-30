# Testes do backend

Os testes exercitam requisições HTTP reais da aplicação pelo `WebApplicationFactory`, usando JWT real, banco SQLite em memória, relógio controlável e envio de e-mail capturado em memória. Cada teste cria seu próprio host e dados; não usa o seed de desenvolvimento nem depende de SQL Server, Mailpit ou outro servidor.

O fluxo HTTP principal usa o servidor de teste em memória. `LiveServerReviewTests` acrescenta um servidor Kestrel em loopback, com porta escolhida pelo sistema, e outro `HttpClient` que passa pela conexão TCP real. Verifica saúde, rejeição de acesso anônimo, login e criação/consulta de reserva, mantendo SQLite e captura de e-mail isolados.

Cobertura: autenticação e validação JWT, autorização administrativa, cadastro com hash, recuperação de senha, propriedade dos agendamentos, validação de referências/atividade/datas, preço calculado no servidor, conflitos por duração, edição e cancelamento com histórico. Não implementa nem exige os endpoints de catálogo ou Swagger das issues #22/#24.

Os arquivos `AuthReviewTests`, `AppointmentReviewTests` e `ApiReviewTests` cobrem as correções da revisão: redefinição durante conversão/rehash de senha, mudança de e-mail durante emissão, consumo concorrente de código, exclusão de conta com histórico, estados da listagem Web e validação decimal em pt-BR/en-US. As intercalações de recuperação são controladas por implementações de teste do hasher; não são uma simulação de carga nem uma prova de bloqueios do SQL Server. `DesignTimeReviewTests` confere os parâmetros recebidos pela fábrica do EF sem abrir conexão.

Após restaurar as dependências, executar a partir da raiz da solução, onde `global.json` seleciona o SDK .NET 10 e o runner Microsoft.Testing.Platform:

```powershell
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --no-restore --results-directory TestResults -- --report-trx --report-trx-filename backend.trx
```

O relatório TRX é fornecido pelo pacote `Microsoft.Testing.Extensions.TrxReport`. A sintaxe MTP usa `--project` e `--report-trx`; `--logger` é uma opção do runner VSTest. O pacote nativo SQLite tem uma referência direta à versão corrigida, sem mudar a API do provedor EF.

SQLite valida os fluxos relacionais portáveis. Estes testes não demonstram o funcionamento de migrações, collation, bloqueios ou concorrência em SQL Server; essa verificação precisa usar o provedor real. O teste de sobreposição é sequencial e não é apresentado como prova de duas requisições concorrentes.

Fontes de configuração: [testes de integração ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0), [testes com SQLite](https://learn.microsoft.com/en-us/ef/core/testing/testing-without-the-database), [limites dos provedores de teste](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy).
