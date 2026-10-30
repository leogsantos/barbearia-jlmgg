# Backend da Barbearia JLMGG

Esta entrega implementa as tarefas de backend atribuídas a Guilherme nas issues #7, #8, #9, #10, #23 e #26, com testes e os textos técnicos das issues #27 e #29. A base utilizada é a branch `setup/solution-multi-projeto`, commit `e0419c7`. As consultas de catálogo (#22), Swagger (#24), contrato geral (#6) e seed de desenvolvimento (#25) permanecem com seus responsáveis, conforme as atribuições conferidas no GitHub.

## Como as partes funcionam

`BarberShop.Api` recebe JSON, valida os campos e aplica autenticação JWT. Seus controllers chamam os serviços de `BarberShop.Core`; eles não fazem a regra de disponibilidade. `BarberShop.Web` mantém os cookies e os formulários existentes e chama os mesmos serviços do Core. Não houve alteração em Views, CSS, JavaScript ou Flutter.

`AgendamentoService` valida os dados, consulta os registros ativos e verifica sobreposição considerando a duração inteira dos serviços. Os intervalos são `[início, fim)`: uma reserva pode começar exatamente quando outra termina. No SQL Server, a operação usa transação Serializable e bloqueia a linha do barbeiro para serializar alterações da agenda. O preço vem do serviço cadastrado e o status inicial é `Confirmado`. Cancelar muda para `Cancelado` e mantém o histórico. Reservas canceladas ou concluídas não podem ser editadas.

`AuthService` centraliza cadastro, login e recuperação. Novas senhas e novos códigos são armazenados como hash com `PasswordHasher<Usuario>`. A recuperação envia seis dígitos por e-mail, com validade de 15 minutos, uso único e limite de cinco erros. Uma solicitação nova invalida a anterior; os pedidos têm intervalo mínimo e limite por conta. A resposta pública não revela se o e-mail existe. A migration `RecuperacaoSenha` cria a tabela necessária e os índices de unicidade.

O JWT tem assinatura, emissor, público e expiração validados. Os endpoints também conferem se a conta continua ativa, se o papel continua válido e se a senha continua sendo a mesma credencial da sessão. Redefinir a senha invalida o marcador de cookies e tokens anteriores. A chave de assinatura é obrigatória no ambiente, com pelo menos 32 bytes; nenhuma chave de execução foi gravada no código.

Para contas antigas, a compatibilidade com senha em texto puro ocorre somente após um login correto, que imediatamente substitui a senha pelo hash. Isso não converte contas que ainda não fizeram login. A conversão completa do banco e os hashes dos dados iniciais devem ser alinhados com a tarefa de seed #25.

Na revisão, a conversão e o rehash passaram a usar uma atualização condicionada à credencial anterior. Assim, um login que começou antes de uma redefinição não consegue gravar a senha antiga por cima da nova. O código de recuperação também fica vinculado ao e-mail de destino; alterar o endereço ou desativar a conta invalida os códigos pendentes.

A exclusão administrativa de uma conta com agendamentos retorna 409 e orienta a desativação pela edição, preservando o histórico. Contas sem agendamentos continuam podendo ser excluídas. Na listagem antiga da Web, somente reservas confirmadas são apresentadas, porque a interface usa esse rótulo fixo nos cartões; o histórico completo continua disponível no Core, na API e na administração.

O cadastro administrativo de serviços valida os limites decimais com cultura invariável. Isso permite executar a mesma entrada JSON em servidores configurados em português ou inglês, sem lançar uma exceção ao interpretar os limites da anotação.

## Endpoints implementados

A tabela descreve a implementação entregue para integração. A aprovação do contrato geral com o mobile continua na issue #6; este arquivo não declara essa aprovação.

| Método e endereço | Acesso | Resultado principal |
|---|---|---|
| GET `/health` | Público | 200 com `{ "status": "ok" }` |
| POST `/api/auth/cadastro` | Público | 201 com os dados públicos da nova conta Cliente |
| POST `/api/auth/login` | Público | 200 com `token`, `expiraEm` e `usuario`; 401 para credenciais inválidas |
| POST `/api/auth/esqueci-senha` | Público | 200 com mensagem genérica |
| POST `/api/auth/redefinir-senha` | Público | 200 após código válido; 400 para código inválido, expirado ou usado |
| GET `/api/agendamentos/meus` | Autenticado | 200 com o histórico do próprio usuário |
| GET `/api/agendamentos/{id}` | Proprietário | 200; 403 para reserva alheia; 404 para ID inexistente |
| POST `/api/agendamentos` | Autenticado | 201 com a reserva e cabeçalho Location |
| PUT `/api/agendamentos/{id}` | Proprietário | 200 com a reserva atualizada |
| POST `/api/agendamentos/{id}/cancelar` | Proprietário | 204; repetição do cancelamento também retorna 204 |
| POST `/api/admin/servicos` | Admin | 201 com o serviço cadastrado |
| POST `/api/admin/barbeiros` | Admin | 201 com o barbeiro cadastrado |

Erros JSON seguem `{ "erro": "mensagem" }`. Validação retorna 400; ausência ou invalidação da autenticação, 401; acesso sem permissão, 403; recurso inexistente, 404; conflito de agenda ou estado, 409. Falhas inesperadas retornam 500 com mensagem genérica.

Os DTOs de entrada rejeitam campos desconhecidos na API. O cliente não pode enviar `usuarioId`, `tipoUsuario`, `status` ou `valorTotal` onde esses campos não fazem parte do pedido. Isso impede que campos internos sejam aceitos por engano. As respostas não serializam a entidade Usuario nem seu hash de senha.

### Exemplos de entrada

Cadastro:

```json
{"nome":"Cliente de exemplo","email":"cliente@example.com","telefone":"11999999999","senha":"EscolhaUmaSenhaForte"}
```

Login:

```json
{"email":"cliente@example.com","senha":"EscolhaUmaSenhaForte"}
```

Criação e alteração de agendamento:

```json
{
  "servicoId": 1,
  "barbeiroId": 1,
  "dataHora": "2026-11-10T14:00:00",
  "nomeCliente": "Cliente de exemplo",
  "telefoneCliente": "11999999999",
  "observacoes": "Preferência informada pelo cliente"
}
```

`dataHora` representa a hora local de São Paulo, sem `Z` ou deslocamento UTC. A data precisa estar no futuro; atualize o exemplo quando for testar. IDs precisam existir e estar ativos. Preço nulo é preservado como “A consultar”. Regras de expediente ou cancelamento até duas horas antes não foram inventadas: dependem da definição do grupo.

Recuperação:

```json
{"email":"cliente@example.com"}
```

Redefinição, com o código recebido por e-mail:

```json
{"email":"cliente@example.com","codigo":"CODIGO_RECEBIDO","novaSenha":"OutraSenhaForteEscolhida"}
```

## Configuração e execução

Use SDK .NET 10. O arquivo `global.json` permite o feature band estável instalado da versão 10. O servidor SQL Server e o Mailpit seguem a infraestrutura já preparada pelo grupo. A API usa a porta 5174 do perfil de desenvolvimento.

Arquivos `.env` não são carregados automaticamente por `dotnet run`. Defina as variáveis no terminal, no perfil de execução ou no ambiente do container. A integração da infraestrutura deve repassar esses valores para os processos; `.env.example` apenas documenta os nomes.

```powershell
# Na raiz do projeto. A chave é criada somente no ambiente deste terminal.
$env:Jwt__Key = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Jwt__Issuer = 'BarberShop.Api'
$env:Jwt__Audience = 'BarberShop.Mobile'
$env:Smtp__Host = 'localhost' # Dentro do devcontainer: mail
$env:Smtp__Porta = '1025'
$env:Smtp__Remetente = 'nao-responda@barbearia.local'
$env:Smtp__HabilitarSsl = 'false' # Somente o Mailpit local

# Defina ConnectionStrings__DefaultConnection para o SQL Server de desenvolvimento.
dotnet restore barbearia-jlmgg.slnx
dotnet tool restore
dotnet run --project src/BarberShop.Api
dotnet run --project src/BarberShop.Web
```

Execute os dois últimos comandos em terminais separados, com as variáveis necessárias em cada um. Em Development, a API aplica as migrations ao iniciar, conforme o setup original. A nova migration foi gerada e revisada; nenhum banco existente foi atualizado durante esta entrega. Confira duplicidades de e-mail antes de aplicar o novo índice único a dados legados. Para revisar o SQL antes da aplicação:

```powershell
dotnet ef migrations script --idempotent --project src/BarberShop.Core --startup-project src/BarberShop.Api
```

O backend da Web agora exige o campo `codigo` na redefinição de senha. O JavaScript antigo simula esse código e precisa ser integrado pelo responsável da interface; nenhuma simulação de código foi mantida no servidor. Os endpoints JSON podem ser testados diretamente enquanto essa integração é realizada.

## Testes e integração

As instruções de execução estão em [tests/BarberShop.Tests/README.md](../tests/BarberShop.Tests/README.md). Os testes criam seus próprios usuários, hashes e dados em SQLite em memória. O seed do colega e o banco de trabalho não são usados. O relatório da execução fica em [docs/evidencias/testes.md](evidencias/testes.md).

Os testes de SQL Server verificam modelo e geração de scripts sem abrir conexão; não substituem a aplicação da migration e a prova de concorrência no servidor real. O teste de SMTP usa um capturador local; a entrega ao Mailpit do ambiente do grupo ainda precisa ser conferida. Swagger, catálogo e a aprovação do contrato devem ser integrados às respectivas issues antes de encerrar a issue guarda-chuva #7.

A revisão também inicia o Kestrel em uma porta temporária de loopback e usa uma conexão HTTP real para verificar saúde, autenticação e criação/consulta de reserva. Esse cenário mantém o banco e o e-mail isolados da suíte. A explicação dos arquivos e dos fluxos está em [explicacao-do-backend.md](explicacao-do-backend.md).

Os textos técnicos estão em [etapa-4.md](textos/etapa-4.md) e [etapa-6.md](textos/etapa-6.md). Os diagramas e pendências de evidência ficam junto deles. A revisão por outro integrante e os prints de Swagger continuam etapas da integração do grupo.
