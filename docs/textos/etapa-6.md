# Etapa 6 — Orientação a objetos, camadas e manutenção

A solução organiza as responsabilidades em três projetos principais: `BarberShop.Web`, `BarberShop.Api` e `BarberShop.Core`. A Web reúne controllers MVC, páginas Razor e arquivos de apresentação. A API define rotas HTTP, autenticação bearer e serialização JSON. O Core contém entidades, contratos, autenticação, serviços de agendamento e administração, acesso aos dados e utilitários. Web e API referenciam o mesmo projeto compartilhado, permitindo reutilizar as regras de negócio independentemente da forma de apresentação.

**Figura 2 — Dependências entre os projetos e recursos de infraestrutura.**

```mermaid
flowchart TD
    W[BarberShop.Web<br/>MVC, Razor e cookie] --> C[BarberShop.Core<br/>Contratos, entidades e serviços]
    A[BarberShop.Api<br/>Controllers HTTP e JWT] --> C
    C --> D[AppDbContext / Entity Framework Core]
    D --> SQL[SQL Server configurado na aplicação]
    C --> E[IEmailSender]
    E --> SMTP[SmtpEmailSender]
    T[BarberShop.Tests<br/>Hosts de integração] -.-> W
    T -.-> A
    T -.-> S[SQLite em memória<br/>TestClock e CapturingEmailSender]
```

Fonte: elaboração própria a partir das referências dos projetos e dos registros de dependências.

O encapsulamento aparece nas entidades existentes. Em `Usuario`, por exemplo, os campos `nome`, `email` e `senha` são privados, enquanto propriedades públicas oferecem acesso controlado pela estrutura da classe. `Agendamento` aplica organização semelhante a status, contato e observações. Esses acessores ainda atribuem os valores diretamente; a validação das operações fica nos serviços e nas anotações dos contratos. Assim, a restrição de acesso aos campos e a aplicação das regras ocupam pontos identificáveis do código.

A herança é empregada em extensões do framework. Os controllers Web derivam de `Controller`, os controllers da API derivam de `ControllerBase` e `RegraNegocioException` deriva de `Exception`, acrescentando o código de resposta para falhas esperadas. Nos testes, `TestClock` deriva de `TimeProvider` e sobrescreve `GetUtcNow()`. Esse exemplo permite alterar o tempo observado pelos serviços e avaliar vencimentos sem aguardar minutos reais. As entidades de domínio permanecem classes próprias; a implementação não define uma hierarquia de pessoas ou usuários especializados.

O polimorfismo por interfaces aparece em `IAuthService`, `IAgendamentoService` e `IEmailSender`. Controllers solicitam os contratos de autenticação e agendamento pelo construtor, recebendo `AuthService` e `AgendamentoService` do contêiner. Para e-mail, a aplicação utiliza `SmtpEmailSender`, enquanto a suíte substitui essa dependência por `CapturingEmailSender`. O serviço de autenticação mantém a mesma chamada `EnviarAsync`, e cada implementação fornece o comportamento apropriado. Essa substituição é possível porque ambas cumprem o contrato estabelecido.

O registro é centralizado em `AddBarberShopServices`. Autenticação e agendamento têm duração vinculada ao escopo; `TimeProvider.System` é registrado como singleton e pode ser substituído nos testes. A injeção pelo construtor torna as dependências explícitas e concentra sua composição na inicialização. A [documentação de injeção de dependência do .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/overview) descreve essa separação entre o consumidor de um contrato, sua implementação e o registro no contêiner.

Na configuração do banco, `DefaultConnection` fica reservada à API para migrations e seed, enquanto Web e API exigem `RestrictedConnection` com o login SQL `barber_app_user`. A migration associa esse login a uma role própria, limitada a leitura, inclusão e atualização das tabelas operacionais, além da execução das procedures previstas. O provisionamento usa `BARBER_APP_PASSWORD` externo ao repositório. O teste ponta a ponta foi executado com sucesso em SQL Server local, incluindo `barber_app_user`; isso valida os fluxos cobertos pelo teste, mas não representa implantação em produção. A procedure `sp_AgendamentosPorBarbeiro` é objeto do banco e não é chamada diretamente pela API ou Web; sua existência e execução são verificadas no teste de integração.

A persistência utiliza Entity Framework Core diretamente nos serviços. `AppDbContext` disponibiliza conjuntos como `Usuarios`, `Servicos` e `Agendamentos`; acompanha alterações e as grava por `SaveChangesAsync`. Esse ciclo corresponde à unidade de trabalho descrita pela [documentação do DbContext](https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/). A solução não acrescenta um repositório personalizado ou genérico. Consultas de apoio à apresentação administrativa permanecem nos controllers; regras compartilhadas de autenticação e agenda ficam no Core. Essa escolha mantém uma separação prática de responsabilidades sem multiplicar classes intermediárias.

No MVC, views apresentam informações e controllers adaptam entradas e resultados ao protocolo. Por exemplo, a Web converte o resultado do agendamento para os nomes esperados pelo JavaScript existente, enquanto a API devolve o DTO estruturado. Ambos invocam `IAgendamentoService`, concentrando o cálculo do preço, a propriedade do registro e a verificação de conflitos. Uma correção nessas regras passa a atender as duas aplicações pela mesma implementação.

As operações assíncronas recebem `CancellationToken`, permitindo encaminhar o cancelamento da requisição às consultas e gravações. Falhas esperadas utilizam `RegraNegocioException`; exceções inesperadas são registradas pelo `AppLogger`. Nas mutações de agenda, o bloco `finally` descarta a transação, permitindo desfazer operações que não chegaram ao commit. O tratamento dos recursos acompanha o fluxo de execução do serviço.

A manutenção é apoiada por testes de integração com o pipeline da aplicação hospedado por `WebApplicationFactory`, banco SQLite isolado e dependências controláveis. Os cenários incluem acesso por perfil, alteração indevida de campos, credenciais e ciclo de vida dos agendamentos. O isolamento permite repetir as verificações sem utilizar dados operacionais. A suíte verifica a coerência entre modelo e migrações e a geração de script idempotente sem abrir conexão SQL Server. Bloqueios, collation, concorrência e execução das migrações nesse servidor exigem validação com o provedor real.

## Referências

MICROSOFT. **.NET dependency injection**. Microsoft Learn, s.d. Disponível em: [https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/overview](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection/overview). Acesso em: 22 out. 2026.

MICROSOFT. **DbContext Lifetime, Configuration, and Initialization**. Microsoft Learn, s.d. Disponível em: [https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/](https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/). Acesso em: 22 out. 2026.
