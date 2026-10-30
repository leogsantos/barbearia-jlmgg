# Como o backend da Barbearia JLMGG funciona

Este guia explica o código entregue para você conseguir acompanhá-lo, testá-lo e apresentá-lo ao grupo ou ao professor. Ele segue as issues de backend #7, #8, #9, #10, #23 e #26. Os textos das etapas escritas estão em `docs/textos`; este arquivo é um apoio para entender a implementação.

O resultado atual tem uma API que recebe JSON, serviços compartilhados com o site, autenticação por JWT na API, autenticação por cookie no site e testes automatizados. A contagem e o resultado da execução mais recente ficam em [evidência dos testes](evidencias/testes.md). Essa evidência deve ser consultada depois de qualquer mudança no código.

O contrato geral com o mobile (#6), o catálogo da API (#22), o Swagger (#24) e o seed de desenvolvimento (#25) continuam nas tarefas dos colegas. A implementação pode ser revisada junto dessas entregas; não significa que o contrato já foi aprovado pelo grupo.

## Primeiro, encontre cada parte

| O que você quer entender | Arquivo principal | Issue relacionada |
| --- | --- | --- |
| Como a API é montada e protege as requisições | [Program.cs da API](../src/BarberShop.Api/Program.cs) | #7 e #8 |
| Como o token é criado | [JwtTokenService.cs](../src/BarberShop.Api/Authentication/JwtTokenService.cs) | #8 |
| Quais campos chegam no login, cadastro e recuperação | [AuthRequests.cs](../src/BarberShop.Api/Contracts/AuthRequests.cs) | #8 e #9 |
| Endereços de autenticação | [AuthController.cs](../src/BarberShop.Api/Controllers/AuthController.cs) | #8 e #9 |
| Endereços dos agendamentos | [AgendamentosController.cs](../src/BarberShop.Api/Controllers/AgendamentosController.cs) | #7 e #23 |
| Regras de data, preço, proprietário e disponibilidade | [AgendamentoService.cs](../src/BarberShop.Core/Services/AgendamentoService.cs) | #10 e #23 |
| Hash de senha e recuperação por código | [AuthService.cs](../src/BarberShop.Core/Authentication/AuthService.cs) | #9 |
| Cadastro administrativo de serviços e barbeiros | [AdministracaoController.cs](../src/BarberShop.Api/Controllers/AdministracaoController.cs) e [AdministracaoService.cs](../src/BarberShop.Core/Services/AdministracaoService.cs) | #8 |
| Como o servidor entrega as dependências às classes | [DependencyInjection.cs](../src/BarberShop.Core/DependencyInjection.cs) | #10 |
| Tabelas e índices usados pelo EF Core | [AppDbContext.cs](../src/BarberShop.Core/Data/AppDbContext.cs) | #9 e #10 |
| Testes da API e do site | [pasta de testes](../tests/BarberShop.Tests) | Verificação das issues entregues |

## Issue #10: por que existem Core, Web e Api

O projeto foi dividido para que duas interfaces possam usar as mesmas regras. O site apresenta páginas Razor ao navegador. A API apresenta dados JSON ao aplicativo ou a outro cliente HTTP. O Core contém os modelos, o acesso ao banco e os serviços usados pelos dois projetos.

```mermaid
flowchart LR
    Navegador --> Web[BarberShop.Web\nControllers e Razor]
    Aplicativo --> Api[BarberShop.Api\nControllers e JSON]
    Web --> Core[BarberShop.Core\nAuthService e AgendamentoService]
    Api --> Core
    Core --> Banco[(Banco de dados)]
```

Imagine que o cliente tenta reservar um barbeiro às 14h30. Se o site e a API tivessem uma verificação própria de disponibilidade, uma correção poderia ser aplicada em um lugar e esquecida no outro. Aqui, os dois chamam `AgendamentoService`. A regra fica em uma implementação compartilhada.

O controller cuida da conversa HTTP: recebe os campos, identifica o usuário, chama o serviço e escolhe a resposta. O serviço decide se a operação pode acontecer. O `AppDbContext` consulta e salva as entidades no banco pelo Entity Framework Core.

O padrão de acesso a dados adotado usa EF Core diretamente nos serviços. Não foi criada uma camada adicional de repositórios com métodos que apenas repetem chamadas do EF. O `DbContext` acompanha as alterações das entidades e coordena o `SaveChangesAsync`; os `DbSet`, como `Usuarios` e `Agendamentos`, dão acesso às coleções persistidas. Ao apresentar, descreva essa decisão concreta, sem afirmar que existe uma interface de repositório que o código não possui.

### Onde aparecem orientação a objetos e interfaces

O encapsulamento aparece quando o serviço mantém detalhes da regra em métodos privados, como a consulta de disponibilidade, e expõe operações que fazem sentido para o sistema, como criar ou cancelar. Quem chama `CriarAsync` não precisa repetir o algoritmo de sobreposição. Nas entidades há propriedades e campos privados; elas representam os dados, enquanto as regras desta entrega ficam principalmente nos serviços.

A herança pode ser mostrada em exemplos existentes: `AgendamentosController` deriva de `ControllerBase`, `AppDbContext` deriva de `DbContext` e `TestClock` deriva de `TimeProvider`. Não foram criadas subclasses de domínio `Cliente` e `Admin`; os perfis estão no campo `TipoUsuario`. Não apresente uma hierarquia de classes que não existe.

O polimorfismo fica fácil de demonstrar com `IEmailSender`. `AuthService` pede essa interface e chama `EnviarAsync`. Na execução normal recebe `SmtpEmailSender`; no teste recebe `CapturingEmailSender`. As implementações diferentes atendem ao mesmo contrato C#. `TestClock.GetUtcNow()` também substitui o comportamento do relógio da classe base.

Uma interface C#, como `IAgendamentoService`, descreve os métodos que uma implementação deve oferecer. Já o contrato HTTP da issue #6 descreve métodos, endereços, campos JSON, permissões e respostas da API. Os dois usam a palavra contrato, mas documentam fronteiras diferentes.

### O que significa injeção de dependência

Veja a assinatura de `AgendamentosController`:

```csharp
public sealed class AgendamentosController(IAgendamentoService agendamentos) : ControllerBase
```

O controller declara que precisa de um `IAgendamentoService`. Ele não constrói um serviço manualmente com `new`, nem escolhe a conexão do banco. Em `DependencyInjection.cs`, o registro relaciona a interface à classe que será entregue:

```csharp
services.AddScoped<IAgendamentoService, AgendamentoService>();
```

Quando chega uma requisição, o ASP.NET Core resolve essa dependência e também fornece o `AppDbContext` e o relógio de que o serviço precisa. Isso facilita trocar o relógio e o envio de e-mail nos testes sem trocar o código da regra de negócio.

Os tempos de vida usados têm propósitos diferentes:

| Registro | Comportamento neste projeto |
| --- | --- |
| `Scoped` | Um serviço como `AuthService`, `AgendamentoService` ou `AppDbContext` pertence ao escopo da requisição. Não compartilha o contexto de alterações com outros pedidos simultâneos. |
| `Singleton` | O `TimeProvider` é compartilhado. Na execução normal representa o relógio do sistema; nos testes pode ser substituído por um relógio controlável. |
| `Transient` | Uma implementação de envio de e-mail é criada conforme a resolução da dependência. A configuração SMTP é fornecida por opções. |

### Por que os métodos usam async e await

Uma consulta ao banco ou um envio de e-mail pode demorar. `async` e `await` permitem aguardar esse trabalho de entrada e saída sem manter uma thread bloqueada durante toda a espera. O retorno `Task<T>` representa um resultado que será concluído; `Task` representa uma operação sem um valor de retorno.

Em `await context.SaveChangesAsync(ct)`, o método só continua depois de a gravação terminar. Usar `async` não significa que o sistema passa a executar todas as linhas ao mesmo tempo. A ordem necessária continua explícita: validar, consultar, alterar e salvar.

O `CancellationToken ct` é repassado às operações assíncronas. Ele permite que o servidor interrompa trabalho pendente quando a requisição é cancelada. Não é uma autorização para deixar metade de uma transação confirmada; commit e rollback continuam responsáveis pela consistência do banco.

## Issues #7 e #23: da entrada JSON ao agendamento salvo

O arquivo [AgendamentoRequest.cs](../src/BarberShop.Core/Contracts/AgendamentoRequest.cs) define o pedido aceito pelo serviço. É um DTO, uma classe feita para transportar os campos de uma operação. Ele não é a entidade completa do banco.

Exemplo de pedido para `POST /api/agendamentos`:

```json
{
  "servicoId": 1,
  "barbeiroId": 1,
  "dataHora": "2026-11-10T14:00:00",
  "nomeCliente": "Carlos Mendes",
  "telefoneCliente": "11999999999",
  "observacoes": "Preferência informada pelo cliente"
}
```

A data do exemplo deve ser atualizada se já tiver passado. Os identificadores precisam existir no banco e estar ativos.

O pedido não contém `usuarioId`, `valorTotal` nem `status`. O usuário é obtido da identidade autenticada. O preço é consultado no serviço cadastrado. O status de uma nova reserva é definido como `Confirmado` pelo servidor. Isso impede que uma pessoa tente reservar em nome de outra ou envie um preço diferente alterando o JSON.

Na API, `JsonUnmappedMemberHandling.Disallow` rejeita propriedades desconhecidas. Enviar `"valorTotal": 0` não reduz o preço: produz uma resposta 400 porque esse campo não pertence ao DTO de entrada. As respostas usam DTOs públicos e não serializam a entidade `Usuario` com seu hash de senha.

### O caminho da criação

1. O middleware autentica o JWT.
2. O ASP.NET Core lê o JSON e valida os campos do DTO.
3. `AgendamentosController.Criar` identifica o usuário e chama `CriarAsync`.
4. `AgendamentoService` confere o usuário, o barbeiro, o serviço e a categoria ativos.
5. O serviço valida a data e o intervalo ocupado pelo atendimento.
6. O servidor preenche proprietário, preço e status e salva a reserva.
7. O controller devolve 201, o DTO da reserva criada e o cabeçalho `Location` com o endereço para consultá-la.

O Core também valida a operação. Isso importa porque a Web pode chamar o serviço sem passar pela validação JSON da API. Regras de negócio não dependem apenas da aparência ou dos controles de uma tela.

### Por que o preço é calculado no servidor

O cliente escolhe um `servicoId`. O banco informa o preço daquele serviço. Um serviço com `Preco = null` continua com `ValorTotal = null`, que a interface pode apresentar como “A consultar”. Não é o mesmo que um preço de zero reais.

Na edição, o serviço também recarrega o preço a partir do serviço selecionado. Assim, o navegador não consegue apagar ou substituir o preço enviando um valor próprio. O valor armazenado na reserva é o valor definido no momento dessa criação ou edição; consultar uma reserva não recalcula seu preço automaticamente.

### Como a data e o fuso são tratados

`dataHora` representa a hora local de São Paulo. O contrato atual espera uma data sem `Z` e sem deslocamento, como `2026-11-10T14:00:00`. O `DateTime` recebido deve ter `Kind = Unspecified`; o significado de São Paulo é definido pela regra do sistema, e não inferido do fuso do computador que executa o servidor.

Para saber se a reserva está no passado, o serviço obtém o instante UTC de `TimeProvider` e o converte para `America/Sao_Paulo`. Isso evita comparar a hora de São Paulo com uma hora local diferente da máquina do servidor.

Já a validade de tokens e códigos de recuperação usa instantes UTC. São situações distintas: o agendamento é uma hora marcada na agenda da barbearia; a expiração é um intervalo de tempo contado a partir de um instante.

### Como o conflito usa a duração inteira

O sistema considera o intervalo `[início, fim)`. O colchete significa que o início pertence ao atendimento; o parêntese significa que o instante exato do fim já pode ser o começo do próximo.

Um corte de 45 minutos que começa às 14h termina às 14h45:

| Nova tentativa para o mesmo barbeiro | Resultado esperado |
| --- | --- |
| 14h, com qualquer duração positiva | Conflito: o horário já está ocupado. |
| 14h30, com 30 minutos | Conflito: há sobreposição entre 14h30 e 14h45. |
| 14h45, com 30 minutos | Permitido: começa exatamente quando o primeiro termina. |
| 14h, para outro barbeiro disponível | Permitido: é outra agenda. |

Na edição, o próprio ID é ignorado na consulta de conflito. Isso permite alterar apenas a observação sem a reserva entrar em conflito com ela mesma. Reservas canceladas não ocupam o intervalo.

As operações usam transação. No SQL Server, há isolamento `Serializable` e bloqueio da linha do barbeiro com `UPDLOCK` e `HOLDLOCK`, para coordenar alterações concorrentes da mesma agenda. O objetivo é que conferir disponibilidade e gravar não sejam duas ações desprotegidas de uma corrida entre pedidos. Esse mecanismo precisa ser exercitado no SQL Server real; os testes SQLite não comprovam os bloqueios desse provedor.

### Consultar, alterar e cancelar

| Operação | Endereço | Comportamento |
| --- | --- | --- |
| Histórico próprio | `GET /api/agendamentos/meus` | Filtra pelo ID da identidade autenticada. Inclui o histórico de cancelamentos. |
| Consulta por ID | `GET /api/agendamentos/{id}` | Confere que o usuário é o proprietário antes de devolver os dados. |
| Alteração | `PUT /api/agendamentos/{id}` | Repete as verificações de atividade, proprietário, data, estado e conflito. |
| Cancelamento | `POST /api/agendamentos/{id}/cancelar` | Muda o status para `Cancelado` e preserva a linha no banco. Retorna 204 sem corpo. |

O endpoint de cancelamento é idempotente: repetir a operação para a reserva já cancelada também retorna 204 e não cria um novo efeito. Uma reserva cancelada ou concluída não pode ser editada para voltar a ser confirmada por esse fluxo.

O Core tem um parâmetro para operações administrativas sobre reservas. Os endpoints de agendamento da API apresentados aqui seguem o fluxo do proprietário; eles não passam uma autorização administrativa irrestrita apenas porque um token tem o papel Admin.

## Issue #8: autenticação JWT e autorização por perfil

Autenticação responde quem está fazendo o pedido. Autorização responde se essa pessoa pode executar a operação. Um login correto não concede automaticamente acesso administrativo.

`POST /api/auth/login` recebe e-mail e senha. `AuthController` pede a `AuthService` que confira a conta e a senha. Quando a autenticação é aceita, `JwtTokenService` cria o token. A resposta tem este formato:

```json
{
  "token": "TOKEN_ASSINADO_PELO_SERVIDOR",
  "expiraEm": "INSTANTE_UTC_DE_EXPIRACAO",
  "usuario": {
    "usuarioId": 2,
    "nome": "Carlos Mendes",
    "email": "cliente@example.com",
    "tipoUsuario": "Cliente"
  }
}
```

O cliente envia o token nas próximas chamadas:

```http
Authorization: Bearer TOKEN_ASSINADO_PELO_SERVIDOR
```

### O que há no token

O token contém claims, informações assinadas sobre a identidade e a emissão. Neste projeto aparecem o identificador do usuário (`sub` e `UsuarioId`), o nome, o papel, um identificador da emissão (`jti`) e um marcador da versão da credencial (`CredencialVersao`). A estrutura também informa emissor, público, início de validade e expiração.

A assinatura usa HMAC SHA-256 e uma chave mantida no servidor. Alterar uma claim sem produzir uma assinatura válida faz o token ser rejeitado. Um JWT assinado pode ter seu conteúdo lido: assinatura não é criptografia do conteúdo. Por isso não são colocados nele a senha, o código de recuperação nem o hash original usado para verificar a senha.

`CredencialVersao` é um marcador derivado da credencial persistida. Ele não é o hash original do `PasswordHasher` e não é usado para verificar a senha digitada. Quando a senha armazenada muda, o marcador calculado muda e as sessões anteriores deixam de corresponder ao estado da conta.

### O que o Program.cs verifica

Antes de deixar a chamada chegar ao controller protegido, a API valida assinatura, algoritmo aceito, emissor (`Issuer`), público (`Audience`) e expiração. A configuração utiliza `ClockSkew = TimeSpan.Zero`, sem uma tolerância adicional de minutos além da expiração informada.

Depois da validação do token, `OnTokenValidated` consulta a conta atual no banco. Confere se ela existe, está ativa, mantém o mesmo papel e mantém a versão da credencial. Assim, um token antigo não continua suficiente depois de desativar a conta, mudar o perfil ou redefinir a senha.

Esse desenho exige uma consulta ao banco nas chamadas autenticadas. O token tem formato JWT, mas a aplicação escolheu verificar também o estado atual da conta para invalidar acessos sem esperar toda a validade do token.

### A administração na API

`AdministracaoController` tem `[Authorize(Roles = "Admin")]`. Ele expõe `POST /api/admin/servicos` e `POST /api/admin/barbeiros`. Um usuário Cliente autenticado recebe 403 nessas ações.

O cadastro de serviço aceita categoria, nome, preço e duração. `AdministracaoService` exige categoria ativa, define o serviço como ativo e devolve um DTO público. O preço pode ser nulo. O cadastro de barbeiro aceita nome, iniciais e contatos opcionais, define o registro como ativo e também devolve um DTO. A criação desses registros não implementa os endpoints de leitura do catálogo atribuídos à issue #22.

### Por que o site mantém cookies

O navegador recebe o cookie após o login do site e o envia automaticamente nos pedidos seguintes para aquele site. A aplicação mobile envia um bearer token explicitamente no cabeçalho HTTP da API. O mecanismo de transporte da identidade muda; a regra de conferir a senha permanece no `AuthService` compartilhado.

Um cookie de login não significa que a senha fica armazenada em texto puro dentro dele. A aplicação também verifica o estado atual da conta e o marcador da credencial na validação do cookie. A API responde 401 em JSON para falta de autenticação; páginas MVC podem redirecionar o navegador à tela de login.

## Issue #9: armazenamento de senha e recuperação

### Cadastro e hash

`AuthService.RegistrarAsync` normaliza o e-mail, valida os campos, verifica duplicidade e cria o usuário com `TipoUsuario = "Cliente"`. O pedido não decide o próprio perfil administrativo.

O `PasswordHasher<Usuario>` transforma a senha em um hash próprio para armazenamento. Ele inclui informações de formato, salt e derivação de chave. Não há uma operação de “descriptografar a senha”. No login, `VerifyHashedPassword` verifica a senha apresentada contra o valor persistido. [Referência do PasswordHasher](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.identity.passwordhasher-1?view=aspnetcore-10.0).

Se o formato ou os parâmetros do hash precisarem ser atualizados, a verificação pode indicar `SuccessRehashNeeded`. Nesse caso, após autenticação correta, a aplicação cria uma representação atualizada. A regra de senha atual exige entre 8 e 128 caracteres; não declare requisitos de composição adicionais que não estejam implementados.

Há compatibilidade com contas antigas em texto puro. Ela só deve converter a senha depois de um login correto. Isso não equivale a dizer que todo o banco antigo já foi convertido: contas que não passaram por esse processo ainda precisam do plano de conversão ou redefinição alinhado à issue #25.

### Recuperar exige comprovar acesso ao e-mail

O fluxo tem dois pedidos de backend:

```mermaid
sequenceDiagram
    participant Cliente
    participant API
    participant Core
    participant Email as Serviço de e-mail
    Cliente->>API: esqueci-senha {email}
    API->>Core: solicitar recuperação
    Core->>Email: código com validade de 15 minutos
    API-->>Cliente: mensagem genérica
    Cliente->>API: redefinir-senha {email,codigo,novaSenha}
    API->>Core: verificar código, validade e uso
    Core-->>API: senha alterada e código consumido
    API-->>Cliente: 200
```

Na solicitação, o servidor gera seis dígitos com `RandomNumberGenerator`. O banco guarda o hash do código, seu usuário, criação, expiração, tentativas e encerramento. O código em texto é enviado por e-mail e não volta na resposta pública da API.

O retorno é a mesma mensagem para e-mail existente e inexistente: “Se esse e-mail existir, enviamos um código de recuperação.” Isso evita informar diretamente quais e-mails possuem conta.

Na redefinição, o serviço verifica o código da conta correta, a validade de 15 minutos e o limite de tentativas. Um código expirado, consumido ou incorreto não permite trocar a senha. Um novo pedido permitido encerra o código anterior. A solicitação também tem intervalo mínimo de um minuto e limite de cinco pedidos por hora por conta; tentativas incorretas de confirmação são limitadas a cinco por código.

O campo `Versao`, marcado para controle de concorrência, ajuda o EF a perceber se outra operação alterou aquele registro antes da gravação. Isso é relevante para o consumo único do código. A troca da senha e o consumo bem-sucedido são persistidos juntos pelo serviço.

O hash do código inclui o e-mail normalizado para o qual a mensagem foi enviada. Se o endereço for alterado enquanto a recuperação está sendo emitida, o código destinado ao endereço antigo não recupera a conta pelo novo endereço. A edição administrativa também encerra os códigos pendentes ao mudar o e-mail ou desativar a conta.

Outra situação tratada na revisão foi a atualização do hash durante o login. O cálculo pode demorar e, nesse intervalo, uma recuperação pode gravar uma senha nova. O login só pode converter a senha legada ou atualizar o hash se a credencial persistida ainda for a mesma que ele verificou. O `UPDATE` faz essa condição junto da escrita; se a condição não for atendida, o login é recusado. Isso evita que uma operação mais antiga reverta uma redefinição recente.

`IEmailSender` representa a capacidade de enviar e-mail. `SmtpEmailSender` é a implementação SMTP. No ambiente de desenvolvimento do grupo ela pode falar com Mailpit. Nos testes de recuperação, a interface é substituída por uma implementação que captura a mensagem na memória.

### O que ainda depende da interface existente

O endpoint da Web também exige `codigo` para redefinir a senha. O JavaScript antigo que simula um código fixo precisa ser integrado ao fluxo real pelo responsável pela interface. O backend não aceita a simulação como comprovação. Portanto, a recuperação foi verificada pelos endpoints e testes; não declare que a interação completa das telas antigas já está concluída.

## Issue #26: acesso às telas administrativas do site

As telas de usuários, barbeiros e serviços exigem o papel Admin. A gestão global de agendamentos também é administrativa. As operações do cliente exigem login e verificam a propriedade da reserva.

Editar um usuário administrativo não permite aceitar todos os campos da entidade recebida do formulário. O controller busca o usuário existente e altera apenas os campos permitidos. Senha, perfil e data de criação não podem ser sobrescritos por campos adicionais enviados no formulário de edição. Um usuário novo cadastrado por esse fluxo também nasce com perfil Cliente e senha processada pelo serviço.

Os testes MVC usam login real com cookie. Para os formulários protegidos, eles leem o token antifalsificação do HTML e o reenviam com a operação. Esse token é uma defesa para operações de formulário feitas pelo navegador; ele não substitui a conferência de login, perfil e proprietário.

Excluir um usuário com qualquer agendamento retorna 409 e orienta a desativação pela edição. A relação antiga permite exclusão em cascata; impedir essa remoção conserva o histórico, inclusive reservas canceladas. A verificação e a remoção da conta sem histórico acontecem em uma transação serializável.

A lista antiga do cliente na Web devolve apenas reservas confirmadas, pois os cartões existentes usam esse rótulo fixo. O Core e a API continuam retornando o histórico completo. Essa adaptação evita apresentar uma reserva concluída como confirmada sem alterar o JavaScript de outra tarefa.

## Como interpretar as respostas HTTP

Os códigos ajudam o cliente a entender o resultado sem tentar adivinhar pelo texto da mensagem.

| Código | Significado aplicado ao projeto | Exemplo |
| --- | --- | --- |
| 200 | A operação retornou dados ou uma confirmação com corpo. | Login aceito ou lista de agendamentos. |
| 201 | Um recurso foi criado. | Novo agendamento ou cadastro de usuário. |
| 204 | A operação terminou sem um corpo de resposta. | Cancelamento de agendamento. |
| 400 | Os dados ou o pedido não atendem às regras de entrada. | Data passada, campo desconhecido ou código inválido. |
| 401 | A API não aceitou uma autenticação válida para o pedido. | Token ausente, expirado, alterado ou sessão invalidada. |
| 403 | A identidade foi reconhecida, mas não tem permissão. | Cliente tentando cadastrar barbeiro ou acessar reserva alheia. |
| 404 | O recurso solicitado não foi encontrado. | ID inexistente ou endereço sem rota. |
| 405 | O endereço existe, mas não aceita aquele método HTTP. | Fazer GET na rota de login que aceita POST. |
| 409 | O pedido conflita com o estado atual dos dados. | Intervalo ocupado, e-mail duplicado ou edição de reserva cancelada. |
| 415 | O tipo do conteúdo não é aceito. | Enviar texto de formulário onde se espera JSON. |
| 500 | Houve uma falha inesperada no servidor. | Erro não previsto, tratado sem expor detalhes internos na resposta. |

Os erros JSON seguem `{ "erro": "mensagem" }`. `RegraNegocioException` carrega uma situação conhecida do domínio e o status correspondente. O middleware trata essa exceção e devolve o erro esperado. Exceções inesperadas são registradas e recebem mensagem genérica; uma pilha de execução não deve virar o contrato público da API.

## Configuração, inicialização e migrations

`Program.cs` monta o host e os serviços antes de atender às requisições. Registra o `AppDbContext` com SQL Server, os serviços do Core, os controllers, a validação JWT e a autorização. Depois organiza o pipeline de tratamento de erros, autenticação, autorização e rotas.

`JwtOptions` agrupa chave, emissor, público e duração. O servidor valida essas opções ao iniciar. Uma chave ausente ou curta deve impedir uma inicialização válida, em vez de produzir tokens com um valor improvisado no código. A duração padrão configurada é de 60 minutos.

As variáveis de ambiente usam dois sublinhados para representar níveis, por exemplo `Jwt__Key` para `Jwt:Key`. `.env.example` documenta os nomes e não é um arquivo com a chave real. `dotnet run` não carrega `.env` automaticamente; o terminal ou o ambiente do container precisa fornecer os valores. [Configuração no ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/configuration/?view=aspnetcore-10.0).

A conexão deve apontar para o banco de desenvolvimento escolhido pelo grupo. Fora do container, o nome `mail` do serviço SMTP normalmente é substituído pelo endereço acessível da máquina, como `localhost`. Os comandos e os nomes das variáveis estão em [backend.md](backend.md).

Uma migration descreve uma alteração da estrutura do banco. A migration de recuperação adiciona a tabela e os índices necessários; o snapshot registra como o EF espera que o modelo esteja. Gerar o script mostra o SQL que seria executado. Aplicar a migration é uma etapa diferente, que altera o banco de destino.

`AppDbContextFactory` permite às ferramentas do EF construir o contexto em tempo de desenvolvimento sem precisar iniciar o pipeline HTTP da API. Isso facilita gerar e revisar scripts sem criar um token JWT ou atender requisições. Usar essa fábrica para gerar SQL não demonstra que o banco aceitou o script.

A fábrica lê os arquivos de configuração da API e aceita substituições por ambiente e argumentos. Assim, a ferramenta não assume uma instância `localhost` diferente da configuração usada pela aplicação. A revisão confirmou o comando de verificação de alterações pendentes sem conectar ao SQL Server.

Na configuração atual, a API pode aplicar migrations ao iniciar em Development, conforme `Database:ApplyMigrations`. Isso requer conexão e permissão no SQL Server correto. Os testes HTTP usam o ambiente `Testing` e um schema temporário SQLite; não aplicam a migration ao banco de trabalho. A execução real da migration continua dependente do ambiente do grupo.

## Como os testes demonstram o comportamento

### ApiFactory e ApiTestBase

[ApiFactory.cs](../tests/BarberShop.Tests/ApiFactory.cs) inicia a API com `WebApplicationFactory`. As chamadas percorrem os controllers, autenticação, autorização e serviços reais. Não é um teste que apenas devolve uma resposta HTTP inventada.

A factory troca três dependências de ambiente: SQL Server por SQLite em memória, relógio do sistema por `TestClock` e SMTP por `CapturingEmailSender`. Ela remove a configuração do provedor anterior, mantém a conexão SQLite aberta e cria dados próprios para o cenário. Fechar a conexão destrói aquele banco em memória. [Orientação oficial de testes de integração](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests?view=aspnetcore-10.0).

Os dados incluem Admin, dois clientes distintos, conta inativa, categorias ativas e inativas, serviços com preço e sem preço e barbeiros ativos e inativos. São dados de teste; não substituem nem executam o seed #25.

[ApiTestBase.cs](../tests/BarberShop.Tests/ApiTestBase.cs) reúne operações comuns: fazer login, obter o bearer token, criar reserva, ler JSON e conferir o formato de erro. Isso mantém cada cenário concentrado na regra que pretende comprovar. Cada teste da API tem seu host e seus dados.

### AuthenticationTests

[AuthenticationTests.cs](../tests/BarberShop.Tests/AuthenticationTests.cs) faz login pelo endpoint real e usa o token devolvido numa rota protegida. Também verifica credencial incorreta, conta inativa, falta de token, cadastro duplicado, senha curta e tentativa de escolher o papel Admin.

Os casos de JWT modificam assinatura, expiração, emissor ou público. Para emissor, público e expiração, o teste reassina o token com a chave exclusiva de teste, preservando as demais claims. Assim ele consegue exercitar essas validações sem atribuir toda rejeição a uma assinatura quebrada.

Na recuperação, o teste captura o código no e-mail de teste, tenta códigos errados, usa-o em outra conta, avança o relógio além da validade e tenta reutilizá-lo após sucesso. Depois confere que a senha antiga não autentica e que a nova autentica. Também verifica que um JWT emitido antes da troca de senha é recusado.

### AppointmentTests

[AppointmentTests.cs](../tests/BarberShop.Tests/AppointmentTests.cs) comprova criação, consulta, edição, histórico e cancelamento pelo proprietário. Cria duas identidades para verificar que uma não consegue consultar, editar ou cancelar a reserva da outra.

Os testes de disponibilidade verificam mesmo início, inícios diferentes com sobreposição, horários contíguos e barbeiros diferentes. Uma alteração para intervalo ocupado precisa retornar 409 e preservar os dados anteriores. Uma alteração que mantém o próprio horário deve funcionar.

Os cenários também verificam que preço vem do cadastro, campos internos não são aceitos, referências precisam existir e estar ativas e a data precisa ser futura. Depois do cancelamento, a linha continua no histórico e o intervalo pode ser reservado novamente.

Esses cenários são sequenciais. Eles demonstram a regra de sobreposição e a persistência no ambiente de teste; não provam que duas gravações simultâneas foram coordenadas pelo SQL Server.

### WebAuthorizationTests, HttpContractTests e InfrastructureTests

[WebAuthorizationTests.cs](../tests/BarberShop.Tests/WebAuthorizationTests.cs) usa cookies reais para comparar três situações: anônimo, Cliente e Admin. Também tenta enviar campos de senha e papel no formulário de edição e confere que eles não substituem os valores protegidos. A recuperação da Web é chamada pelo endpoint real, exigindo código, e a sessão anterior é recusada depois da redefinição.

[HttpContractTests.cs](../tests/BarberShop.Tests/HttpContractTests.cs) verifica erros de rota, método e conteúdo: 404, 405 e 415 devem manter o formato de erro JSON da API.

[InfrastructureTests.cs](../tests/BarberShop.Tests/InfrastructureTests.cs) confere o modelo SQL Server e a geração de scripts, com um interceptor que impede abrir conexão. Outro cenário usa o `SmtpEmailSender` real contra um capturador SMTP em loopback. Isso comprova a conversa SMTP local testada; não demonstra entrega no Mailpit do grupo ou em uma caixa de e-mail externa.

### Executar e interpretar o relatório

Os arquivos acrescentados na revisão têm objetivos específicos. [AuthReviewTests.cs](../tests/BarberShop.Tests/AuthReviewTests.cs) controla pontos do cálculo do hash para intercalar login, redefinição, nova solicitação e edição de e-mail, conferindo o resultado persistido. Também verifica limites, falha SMTP e exclusão de usuário com histórico. [AppointmentReviewTests.cs](../tests/BarberShop.Tests/AppointmentReviewTests.cs) acrescenta duração inválida, limites de data, estados e os adaptadores da Web.

[ApiReviewTests.cs](../tests/BarberShop.Tests/ApiReviewTests.cs) confere criação administrativa, categoria e preço inválidos, alteração da conta depois da emissão do token e validação decimal em português e inglês. Essa última verificação cobre uma exceção encontrada na revisão: os limites decimais escritos com ponto eram interpretados na cultura pt-BR antes de validar o pedido. A anotação agora usa cultura invariável.

[LiveServerReviewTests.cs](../tests/BarberShop.Tests/LiveServerReviewTests.cs) sobe o Kestrel em loopback e atravessa uma porta TCP real para verificar saúde, login e reserva. O banco continua sendo SQLite de teste. [DesignTimeReviewTests.cs](../tests/BarberShop.Tests/DesignTimeReviewTests.cs) verifica a substituição dos parâmetros de conexão na fábrica do EF e confirma que a conexão permanece fechada.

Na raiz da solução, depois de restaurar as dependências:

```powershell
dotnet test --project tests/BarberShop.Tests/BarberShop.Tests.csproj --no-restore --results-directory TestResults -- --report-trx --report-trx-filename backend.trx
```

`global.json` seleciona o SDK .NET 10 e o Microsoft.Testing.Platform. O pacote de relatório TRX registra o resultado de cada caso. O resumo aprovado é uma evidência daquela execução, com aquela versão do código; não é prova de que todos os ambientes externos foram configurados.

O SQLite é relacional e útil para esses fluxos, mas difere do SQL Server em recursos e comportamento. Migrations, funções específicas, collation, isolamento e bloqueios precisam ser validados no provedor real. [Estratégia oficial de testes do EF Core](https://learn.microsoft.com/en-us/ef/core/testing/choosing-a-testing-strategy).

## Como apresentar sem exagerar o que está pronto

Uma explicação aplicada pode começar assim: “Implementei os endpoints da minha parte e extraí as regras para serviços no Core. A Web e a API chamam esses serviços. A API usa JWT e o site mantém cookies. O servidor confere proprietário, calcula o preço e verifica sobreposição pela duração do atendimento. A recuperação exige código de e-mail válido e de uso único. Os testes exercitam os endpoints, a persistência de teste e as permissões.”

Se perguntarem por que usar DTO, mostre `AgendamentoRequest`: não tem preço, status ou usuário para o cliente decidir. Se perguntarem por que separar controller e serviço, mostre a chamada de `CriarAsync` e a implementação compartilhada. Se perguntarem como comprovou, abra um teste com resultado observável, por exemplo a tentativa das 14h30 que retorna 409 depois de reservar um serviço de 45 minutos às 14h.

As pendências de integração devem ser ditas com a mesma precisão: contrato com o mobile, Swagger, catálogo e seed continuam com seus responsáveis; a interface antiga de recuperação precisa enviar o código verdadeiro; migrations e concorrência ainda precisam ser exercitadas no SQL Server do grupo; o Mailpit real depende do ambiente. Não foram encontrados serviços Windows, Docker ou ferramentas de SQL disponíveis para demonstrar essas integrações nesta execução.

Quando essas partes estiverem integradas, os testes e as evidências devem ser repetidos e atualizados. Os textos das issues #27 e #29 devem descrever o comportamento que o grupo conseguiu demonstrar, acompanhados dos prints e da revisão exigidos no planejamento.
