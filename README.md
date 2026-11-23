# barbearia-jlmgg

[![CI](https://github.com/leogsantos/barbearia-jlmgg/actions/workflows/ci.yml/badge.svg)](https://github.com/leogsantos/barbearia-jlmgg/actions/workflows/ci.yml)

PIM IV (UNIP): sistema de agendamento para uma barbearia, com site, API REST e app mobile.

**Stack:** SQL Server · ASP.NET Core MVC/Razor (.NET 10) · API REST em C# · Flutter. O andamento do trabalho está nas issues e no quadro do GitHub Projects.

## Estrutura do projeto

```
barbearia-jlmgg/
├── barbearia-jlmgg.slnx
├── src/
│   ├── BarberShop.Core/   # Models, AppDbContext, Migrations
│   ├── BarberShop.Web/    # MVC/Razor (site)
│   └── BarberShop.Api/    # API REST
├── mobile/                # app Flutter (quando criado)
├── docs/                  # contrato da API (api.md)
├── db/
│   └── seeds/             # popular_banco.py (a ser substituído pelo seed em C#, #25)
├── docker-compose.yml
└── .devcontainer/
```

O schema do banco é definido pelas migrations do EF Core (src/BarberShop.Core/Migrations). A BarberShop.Api aplica as migrations e popula os dados iniciais automaticamente (categorias, serviços, barbeiros e o usuário admin) ao subir em ambiente de Development.

## Como rodar o projeto

Copie `.env.example` para `.env` antes de qualquer um dos dois fluxos abaixo.

### Opção 1 — VS Code + Dev Container (recomendado)

1. Defina `BARBER_APP_PASSWORD` no `.env` (por exemplo, `openssl rand -base64 48`) e, na raiz, execute `docker compose --profile provision up -d db-provision`. Isso inicia o SQL Server e provisiona o login restrito.
2. Abra a pasta no VS Code com a extensão **Dev Containers** instalada e escolha "Reopen in Container".
3. No terminal do container, execute `dotnet run --project src/BarberShop.Api` e, em outro terminal, `dotnet run --project src/BarberShop.Web`. O Compose fornece a conexão restrita. A API usa a conexão administrativa apenas para migrations e seed.

O container traz .NET 10, `dotnet-ef`, GitHub CLI e Flutter (versão fixa em `.devcontainer/post-create.sh`). Faltou alguma ferramenta? Adicione no `devcontainer.json` ou no `post-create.sh` e faça commit, para todo mundo ter o mesmo ambiente. O build do container usa `.container/` (veja `Directory.Build.props`), então não briga com o Visual Studio.

**Flutter no container:** `flutter analyze`, `flutter test` e `flutter run -d web-server --web-port 8080 --web-hostname 0.0.0.0` funcionam. O emulador Android não roda dentro de container: para testar no emulador ou no celular, abra a pasta `mobile/` no Android Studio do seu PC.

### Opção 2 — Visual Studio (sem devcontainer)

1. Defina `BARBER_APP_PASSWORD` no `.env` e suba o banco com o provisionamento: `docker compose --profile provision up -d db-provision`.
2. Guarde a connection string (com a senha do `.env`) nos user-secrets, uma vez só. O valor de `Password` é o `MSSQL_SA_PASSWORD` do seu `.env`:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=BarbeariaJLMGG;User Id=sa;Password=SUA_SENHA;TrustServerCertificate=True;" --project src/BarberShop.Api
   ```
   Configure também `ConnectionStrings:RestrictedConnection` nos user-secrets com `barber_app_user` e `BARBER_APP_PASSWORD`. Não grave essa connection string no repositório.
   Se a porta 1433 já estiver ocupada na sua máquina (ex: SQL Server instalado no Windows), mude `DB_PORT` no `.env` (ex: `14330`), rode `docker compose up -d db` de novo e use essa porta no `Server=` (e `127.0.0.1` no lugar de `localhost` se der timeout).
   Os dois projetos compartilham o mesmo `UserSecretsId`, então um comando vale para ambos. A senha nunca vai para o repositório.
3. Abra `barbearia-jlmgg.slnx` no Visual Studio e rode `BarberShop.Api` (a primeira execução cria as tabelas via migrations) e `BarberShop.Web`.

### Banco de Dados e Dados Iniciais (Seed)

O projeto utiliza um mecanismo de *seed* automático em C# (`DbInitializer`) integrado ao ciclo de vida da API.

Quando você inicia a aplicação em ambiente de desenvolvimento (`Development`):
1. O EF Core aplica automaticamente todas as migrações pendentes no SQL Server.
2. O sistema verifica se o banco já possui dados (idempotência). Caso esteja vazio, ele insere:
   - **Categorias de serviço** (Cabelo, Barba, Combos)
   - **Serviços padrão** com preços e durações
   - **Barbeiros** cadastrados
   - **Usuário Administrador padrão** (com senha criptografada via `PasswordHasher` do ASP.NET Core).

db/
└── seeds/             # (Substituído pelo seed automático em C# na inicialização da API)

#### Credenciais do Admin Padrão
As credenciais do administrador são lidas das configurações da aplicação ou de variáveis de ambiente:
- **E-mail:** `admin@barbeariajlmgg.com` (configurável via `AdminSettings:Email`)
- **Senha:** Configure com user-secrets (`dotnet user-secrets set "AdminSettings:Password" "<senha>" --project src/BarberShop.Api`) ou pela variável de ambiente `AdminSettings__Password`.

### Subir tudo em container (API + site)

Pré-requisito: `.env` criado (`cp .env.example .env`) e o Docker Desktop aberto. Para este modo, preencha também no `.env`:

- `BARBER_APP_PASSWORD`: senha forte para o login de runtime `barber_app_user`;
- `Jwt__Key`: chave aleatória com 32 caracteres ou mais (a Api não sobe sem ela);
- `AdminSettings__Password`: senha do admin criado pelo seed.

Quem usa só `db` e `mail` não precisa dessas duas.

```bash
docker compose --profile deploy up --build
```

A primeira vez demora (baixa as imagens do .NET). Quando os logs pararem de correr:

- Site: http://localhost:5173
- API (Swagger): http://localhost:5174/swagger
- Saúde da API: http://localhost:5174/health
- E-mails (Mailpit): http://localhost:8025

Para desligar: `docker compose --profile deploy down`. O `docker compose up` do dia a dia continua subindo só `db` e `mail`.

### Rodar sem compilar nada (imagens do GitHub Packages)

Cada push na `main` publica três imagens **privadas** em `ghcr.io/leogsantos/barbearia-jlmgg/` (`api`, `web` e `mobile`, com tags `latest` e `sha-xxxxxxx`). Só quem tem acesso ao repositório consegue baixar. Não precisa de .NET, Flutter nem SQL Server instalados, só do Docker.

1. Crie um token em GitHub > Settings > Developer settings > Personal access tokens (classic), com o escopo `read:packages` (e `repo`, porque o repositório é privado). Se a organização usa SSO, autorize o token.
2. Entre no registro e suba tudo:

```bash
docker login ghcr.io -u SEU_USUARIO_GITHUB
cd deploy
docker compose up -d
```

| O quê | Endereço |
|---|---|
| App mobile (Flutter no navegador) | http://localhost:8080 |
| Site (ASP.NET) | http://localhost:5173 |
| API (Swagger) | http://localhost:5174/swagger |
| E-mails (Mailpit) | http://localhost:8025 |

Login de demonstração: `admin@barbeariajlmgg.com` / `Admin#Demo123`. Os valores padrão (senhas, chave JWT) são só de demonstração e estão em `deploy/docker-compose.yml`; para trocar, copie `deploy/.env.example` para `deploy/.env`.

Versões fixadas: SQL Server `2022-CU27-ubuntu-22.04`, Mailpit `v1.21`, nginx `1.27`, .NET 10 (`global.json`) e Flutter `3.47.8` (o mesmo de `.devcontainer/post-create.sh`; para trocar, mude os dois). Para uma versão exata em vez da última: `TAG=sha-abc1234 docker compose up -d`. Para zerar o banco: `docker compose down -v`.

Para subir e já abrir o app, o site, o Swagger e o Mailpit no navegador, use o script da pasta `deploy` (`.brir.ps1` no PowerShell, `./abrir.sh` no Linux/macOS).

**Testar antes de a primeira imagem ser publicada** (ou mudanças no Dockerfile): construa as imagens com os mesmos nomes que o compose espera, na raiz do repositório. O compose usa a imagem local em vez de baixar.

```bash
docker build -f src/BarberShop.Api/Dockerfile -t ghcr.io/leogsantos/barbearia-jlmgg/api:latest .
docker build -f src/BarberShop.Web/Dockerfile -t ghcr.io/leogsantos/barbearia-jlmgg/web:latest .
docker build -t ghcr.io/leogsantos/barbearia-jlmgg/mobile:latest mobile
```

O app mobile na web chama `/api` na própria origem (build com `API_URL=/`) e o nginx encaminha para a Api, então não há CORS nem endereço fixo no build.

### E-mails de teste

O Mailpit expõe a interface web em http://localhost:8025 — é onde caem os e-mails do fluxo de "esqueci minha senha".

---

## Logger

A classe `AppLogger` (`src/BarberShop.Core/Utils/AppLogger.cs`) centraliza os logs do projeto.
Os arquivos são gerados automaticamente em `logs/app-YYYY-MM-DD.log` (rotação diária).
A pasta `logs/` é ignorada pelo git.

### Como usar

```csharp
using BarberShop.Utils;

// Informação geral
AppLogger.Info("Agendamento criado com sucesso.");

// Aviso
AppLogger.Warning("Horário solicitado está próximo de outro agendamento.");

// Erro simples
AppLogger.Error("Falha ao salvar agendamento.");

// Erro com exceção capturada — recomendado no try-catch
try
{
    // ... operação que pode falhar
}
catch (Exception ex)
{
    AppLogger.Error("Erro ao processar agendamento.", ex);
    throw; // re-lança se necessário
}
finally
{
    AppLogger.Info("Bloco finally executado.");
}
```

### Formato do arquivo de log

```
[2026-05-23 14:30:00] [INFO ] Agendamento criado com sucesso.
[2026-05-23 14:30:05] [WARN ] Horário solicitado está próximo de outro agendamento.
[2026-05-23 14:30:10] [ERROR] Erro ao processar agendamento. | System.Exception: ...
```
