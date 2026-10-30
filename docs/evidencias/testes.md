# Evidência dos testes do backend

Execução de 22/10/2026: **100 testes aprovados, zero falhas e zero ignorados**.
SDK .NET 10.0.402, runtime 10.0.13, Microsoft.Testing.Platform e xUnit. O build dos projetos referenciados ocorreu junto da execução.

Início registrado no TRX: `2026-10-22T16:20:36.5390713Z`. Fim: `2026-10-22T16:21:06.6404379Z`.

| Grupo | Casos aprovados |
|---|---:|
| ApiReviewTests | 10 |
| AppointmentReviewTests | 5 |
| AppointmentTests | 22 |
| AuthReviewTests | 12 |
| AuthenticationTests | 21 |
| DesignTimeReviewTests | 1 |
| HttpContractTests | 3 |
| InfrastructureTests | 3 |
| LiveServerReviewTests | 1 |
| WebAppointmentReviewTests | 5 |
| WebAuthorizationTests | 17 |

A fonte primária desta contagem é [backend.trx](backend.trx), copiada diretamente da execução bem-sucedida. Os casos e suas asserções estão em `tests/BarberShop.Tests`.

## Como repetir

Na raiz da solução, com SDK .NET 10 e dependências restauradas:

```powershell
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --no-restore --results-directory TestResults -- --report-trx --report-trx-filename backend.trx
```

## Alcance da evidência

- Requisições HTTP percorrem o pipeline real da Web/API por WebApplicationFactory; os testes usam JWT e login por cookie reais.
- LiveServerReviewTests inicia Kestrel somente em loopback, numa porta temporária, e usa uma conexão TCP real para verificar saúde, acesso anônimo rejeitado, login e criação/consulta de agendamento. O banco continua sendo SQLite de teste.
- Os bancos SQLite em memória e os usuários são próprios de cada cenário; nenhum seed de desenvolvimento ou banco de trabalho foi usado.
- Recuperação usa relógio controlado e e-mail capturado. Um teste adicional exercita SmtpEmailSender real contra um capturador SMTP exclusivamente em loopback, sem enviar mensagens externas.
- O modelo SQL Server foi comparado ao snapshot e os scripts de criação/migração idempotente foram gerados. Um interceptor impede abrir conexão SQL nesses testes.
- O comando dotnet ef migrations has-pending-model-changes também terminou com sucesso, sem alterações pendentes. A fábrica de desenvolvimento leu a configuração da API sem subir o host HTTP.
- Os cenários da revisão cobrem as correções de concorrência da credencial, vínculo da recuperação ao e-mail, exclusão de usuário com histórico, estados da listagem Web e validação decimal em pt-BR/en-US. As intercalações de autenticação usam pontos controlados no hasher de teste; não constituem uma prova de carga ou dos bloqueios do SQL Server.
- A execução da migration, collation e concorrência/bloqueios no SQL Server real, a entrega ao Mailpit e a integração com Swagger/mobile dependem do ambiente e das entregas dos colegas. Os testes em memória não comprovam essas integrações.

A execução terminou com sucesso. O compilador também apresentou avisos de nulabilidade nas Views existentes, cancelamento recomendado em chamadas de teste e dois avisos NuGet de baixa severidade em dependências transitivas do pacote de scaffolding Web preexistente. Esses avisos não foram tratados como falhas de teste nem ocultados.
