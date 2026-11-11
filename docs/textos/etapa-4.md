# Etapa 4 — Desenvolvimento e integração do backend

O backend da Barbearia JLMGG reúne duas aplicações ASP.NET Core: `BarberShop.Web`, responsável pelas páginas Razor e interações do navegador, e `BarberShop.Api`, responsável pelas operações HTTP com JSON. Ambas referenciam `BarberShop.Core`, que concentra os serviços compartilhados. A Web chama esses serviços diretamente; suas operações não dependem de uma chamada HTTP à própria API. Essa organização mantém os fluxos existentes e disponibiliza operações para outros consumidores por uma interface HTTP.

A Web autentica por cookie. Após verificar as credenciais, `AccountController` cria a identidade com identificador, nome, e-mail, perfil e versão da credencial. Na API, `POST /api/auth/login` utiliza o mesmo `IAuthService` e devolve um JWT, seu vencimento e os dados públicos do usuário. `JwtTokenService` assina o token com HMAC-SHA256; a chave é obtida da configuração externa e validada na inicialização. O mecanismo bearer verifica assinatura, emissor, audiência e expiração, conforme a [documentação de autenticação JWT da Microsoft](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0).

Em cada requisição autenticada, a aplicação também confere no banco se a conta permanece ativa, se o perfil corresponde à sessão e se a versão da credencial continua válida. Alterações de senha, desativação e mudança de perfil invalidam sessões anteriores. A API retorna 401 quando falta autenticação válida e 403 quando o acesso é negado. A gestão de usuários, barbeiros, serviços e agenda global exige o perfil `Admin`; operações do cliente utilizam o identificador da sessão.

**Figura 1 — Autenticação e acesso a uma operação protegida.**

```mermaid
sequenceDiagram
    participant C as Consumidor HTTP
    participant A as BarberShop.Api
    participant S as Serviços Core
    participant B as Banco de dados
    C->>A: POST /api/auth/login
    A->>S: AutenticarAsync(email, senha)
    S->>B: Consultar conta ativa
    B-->>S: Dados da conta
    S->>S: Verificar credencial
    S-->>A: Usuário autenticado
    A-->>C: JWT, expiração e usuário público
    C->>A: Authorization: Bearer JWT
    A->>A: Validar assinatura, emissor, audiência e validade
    A->>B: Conferir atividade, perfil e versão da credencial
    A->>S: Executar operação autorizada
    S-->>A: Resultado ou erro de negócio
    A-->>C: Resposta HTTP e JSON
```

Fonte: elaboração própria a partir dos arquivos `Program.cs`, `JwtTokenService.cs` e `AuthService.cs`.

Os agendamentos utilizam `AgendamentoRequest`, composto por serviço, barbeiro, data e hora, nome, telefone e observações. Proprietário, preço e status são determinados pelo servidor. A API rejeita propriedades JSON desconhecidas, evitando que campos adicionais alterem esses valores. `AgendamentoResponse` apresenta os identificadores, nomes associados, horário, status, valor e contato. O horário informado segue a hora local de São Paulo, sem sufixo UTC ou deslocamento. As anotações de validação são complementadas pelo serviço de negócio.

`AgendamentoService` verifica usuário, barbeiro, serviço e categoria ativos, duração positiva e horário futuro. A disponibilidade considera a duração completa e permite horários contíguos; uma reserva cancelada deixa de bloquear o intervalo. Na configuração SQL Server, criação e alteração usam transação serializável e bloqueio da linha do barbeiro. O cancelamento altera o status e preserva o registro. A camada HTTP traduz erros em 400, 403, 404 ou 409; a criação retorna 201 e o cancelamento da API retorna 204. As rotas implementadas abrangem listagem dos próprios agendamentos, consulta individual, criação, alteração e cancelamento.

Na API, `GET /api/agendamentos/meus` seleciona registros do usuário autenticado e `GET /api/agendamentos/{id}` consulta uma reserva específica. A criação utiliza `POST /api/agendamentos`, a alteração utiliza `PUT /api/agendamentos/{id}` e o cancelamento utiliza `POST /api/agendamentos/{id}/cancelar`. O serviço verifica a propriedade antes de liberar consultas ou alterações individuais. As respostas de erro incluem o campo `erro`; falhas inesperadas recebem mensagem genérica, enquanto o registro técnico fica no servidor. Respostas de autenticação apresentam somente informações públicas do usuário. Senhas e hashes não integram os DTOs devolvidos ao consumidor.

Novos cadastros e redefinições armazenam hashes produzidos por `PasswordHasher<Usuario>`. Contas antigas ainda em texto puro têm conversão oportunista: somente um login válido permite substituir a credencial legada pelo hash. Essa compatibilidade não representa conversão antecipada de toda a base. Hashes reconhecidos utilizam a verificação própria do componente, inclusive atualização quando necessária.

A recuperação gera código aleatório de seis dígitos, armazena seu hash e estabelece validade de quinze minutos, uso único e limite de tentativas. Solicitações recebem mensagem genérica, sem confirmar a existência da conta. `IEmailSender` desacopla o envio SMTP; falhas de envio invalidam o código. O token de concorrência protege seu consumo.

A execução da suíte revisada aprovou 100 testes, sem falhas ou casos ignorados. Os cenários incluem JWT, autorização, senhas, recuperação, propriedade da agenda e conflitos, utilizando SQLite e controle do tempo. Um fluxo foi verificado por conexão HTTP local ao Kestrel. O transporte SMTP foi exercitado com capturador local; essa evidência não demonstra entrega ao Mailpit ou funcionamento de um servidor externo.

## Referência

MICROSOFT. **Configure JWT bearer authentication in ASP.NET Core**. Microsoft Learn, s.d. Disponível em: [https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0). Acesso em: 22 out. 2026.
