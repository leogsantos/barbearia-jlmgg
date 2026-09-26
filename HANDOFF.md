# Handoff: PIM IV (barbearia-jlmgg)

Contexto pra continuar no Claude Code. Leo prefere respostas em PT-BR, diretas, e progresso incremental.

## Contexto
- PIM IV do curso de ADS (UNIP), grupo de 5 (João, Leo, Marcos, Guilherme, Gabriel). É continuação do PIM III: a mesma barbearia fictícia.
- Repo: `leogsantos/barbearia-jlmgg` (antes era `pim-3-unip`, agora privado). Clone local do Leo: `F:\barbearia-jlmgg`.
- O professor confirmou:
  1. A empresa é fictícia (continua a barbearia do PIM 3).
  2. O sistema tem que estar funcionando (web + mobile + API + banco), mas pode rodar tudo local.
  3. Reaproveitar texto do PIM 3 exige citar ou reescrever (o sistema da UNIP pega autoplágio).
- Trabalho escrito em ABNT: capa, resumo, abstract, sumário, introdução, desenvolvimento (20 a 30 páginas), conclusão e referências.
- O manual tem 9 etapas: 1 Caracterização, 2 Planejamento (Empreendedorismo), 3 Inclusão/diversidade, 4 Web .NET (API REST, autenticação, segurança, admin), 5 Mobile (telas, fluxo, autenticação, sincronização, API), 6 Arquitetura (POO, camadas, padrões), 7 Banco (modelo lógico, procedures, triggers, otimização, segurança), 8 Cloud/DevOps (containers, CI/CD, monitoramento), 9 Ágil (backlog, sprints, kanban, indicadores).

## Estado atual do código
- `BarberShop/`: um único projeto ASP.NET Core MVC/Razor, `net10.0`, EF Core SqlServer 10.0.8, autenticação por cookie.
  - Controllers: Account, Agendamentoes, Barbeiroes, Servicoes, Usuarios, Home
  - Models: Agendamento, Barbeiro, CategoriaServico, Servico, Usuario
  - `Data/AppDbContext.cs`, `Utils/AppLogger.cs`
  - Solutions: `BarberShop/BarberShop.slnx` e `Backup/pim-3-unip.slnx`
- `db/seeds/popular_banco.py`: script de seed de dados de teste. `BancoSQL/` (CreateDB.sql e o backup `.bak`) foi removido — schema agora só existe via migrations.
- Connection string atual: `Server=.\SQLEXPRESS;Database=BarbeariaJLMGG;Trusted_Connection=True;TrustServerCertificate=True;`
- Ainda não existe: migrations, API REST, JWT, mobile, Dockerfile, CI.
- Problemas de segurança (issue #9):
  - As senhas ficam em texto puro (`u.Senha == senha` no AccountController).
  - `AccountController.RedefinirSenha` troca a senha de qualquer pessoa só com o e-mail.

## Estrutura alvo (issue #1, fazer primeiro, numa branch)
```
barbearia-jlmgg/
├── barbearia-jlmgg.slnx
├── src/
│   ├── BarberShop.Core/   # Models, AppDbContext, Migrations, Services
│   ├── BarberShop.Web/    # MVC/Razor atual (referencia Core)
│   └── BarberShop.Api/    # API REST + JWT (referencia Core)
├── mobile/                # app mobile, fora do devcontainer
├── db/
│   ├── sql/               # procedures e triggers (.sql), aplicados via migration
│   └── seeds/             # popular_banco.py
├── docker-compose.yml
├── .env.example
└── .devcontainer/devcontainer.json
```
Não criar projetos extras (Domain/Repository/Application). Três projetos bastam.

## Decisões técnicas
- **Migrations passam a definir o schema.** `BancoSQL/CreateDB.sql` foi removido. A migration `Inicial` (feita) saiu das entidades atuais e bate com as 5 tabelas que o `CreateDB.sql` tinha. Os dados são fake, então pode recriar o banco do zero.
  - Comando: `dotnet ef migrations add <Nome> -p src/BarberShop.Core -s src/BarberShop.Api`
  - A Api aplica `Database.Migrate()` ao subir, só em Development e só nela (se a Web também aplicar, as duas podem entrar em conflito).
  - Procedures e triggers entram por migration com `migrationBuilder.Sql(...)`, com `DROP ... IF EXISTS` no `Down`.
  - Os dados de exemplo vão por `HasData` ou pelo `popular_banco.py`, com as senhas já em hash.
- **Docker/devcontainer:** o compose tem `db` (SQL Server), `mail` (Mailpit) e `app` (devcontainer `mcr.microsoft.com/devcontainers/dotnet:10.0`).
  - A connection string é passada por variável de ambiente (`ConnectionStrings__DefaultConnection`), então o `appsettings.json` continua funcionando fora do container.
  - Não precisa de script de init no banco: o `Migrate()` já cria a database.
  - Healthcheck com sqlcmd (`/opt/mssql-tools18/bin/sqlcmd -C ...`; em CUs antigas do 2019 o caminho é `/opt/mssql-tools/bin/sqlcmd`).
  - `${MSSQL_SA_PASSWORD:?copie .env.example para .env}` faz o compose falhar com mensagem clara quando falta o `.env`.
  - Fixar a tag do SQL Server numa CU específica, nunca `-latest`.
  - Quem usa Visual Studio (que não abre devcontainer) roda `docker compose up db mail` e conecta em `localhost,1433`.
  - O mobile roda fora do container. No emulador Android, `localhost` do PC é `10.0.2.2`.
  - A imagem do SQL Server é só x86: em Mac com chip M funciona via Rosetta, mais lento.
- **Mailpit** (`axllent/mailpit`, portas 8025 web / 1025 SMTP): recebe os e-mails do fluxo de "esqueci minha senha".
- **Versão do SQL Server: pendente.** Leo pediu 2019 "por compatibilidade". Eu sugeri 2022, porque o 2019 não dá ganho real aqui e já saiu do suporte principal. A única razão real pro 2019 seria o professor ou o laboratório exigir, ou restaurar `.bak` (backup não restaura em versão mais antiga). Se for 2019, configurar `UseSqlServer(conn, o => o.UseCompatibilityLevel(150))`.
- `.env.example`:
  ```env
  MSSQL_IMAGE_TAG=2022-latest          # fixar CU depois do 1º pull
  MSSQL_PID=Express
  MSSQL_SA_PASSWORD=Troque#Esta1Senha
  DB_NAME=BarbeariaJLMGG
  DB_PORT=1433
  ```
- Azure Data Studio foi descontinuado. Pra navegar no banco: SSMS ou a extensão `mssql` do VS Code.

## Divisão do grupo (enquete no WhatsApp)
1. Negócio + texto geral (etapas 1, 2 e 3, introdução/conclusão/resumo, ABNT)
2. Web/API + arquitetura (etapas 4 e 6)
3. Mobile (etapa 5)
4. Banco (etapa 7)
5. DevOps + Scrum (etapas 8 e 9)

Kanban no GitHub Projects do repo.

## Issues (1 a 20, já criadas e com texto revisado)
Labels: `negocio`, `api`, `mobile`, `banco`, `devops`, `prioridade`

| # | Título | Label |
|---|---|---|
| 1 | Setup: solution multi-projeto + devcontainer + migrations | devops, prioridade |
| 2 | Etapa 1: Caracterização da barbearia | negocio |
| 3 | Planejamento da solução (Empreendedorismo em TI) | negocio |
| 4 | Etapa 3: Inclusão, diversidade e acessibilidade (inclui VLibras no `_Layout`) | negocio |
| 5 | Estrutura ABNT do documento | negocio |
| 6 | Definir contrato da API (endpoints) em `docs/api.md` | api, prioridade |
| 7 | Criar API REST (+ Swagger) | api |
| 8 | Autenticação JWT na API (site continua com cookie) | api |
| 9 | Segurança: hash de senha (`PasswordHasher`) e redefinição com código por e-mail (Mailpit) | api, prioridade |
| 10 | Etapa 6: Camadas, Services no Core, DTOs na API | api |
| 11 | Protótipo de telas e fluxo de navegação | mobile |
| 12 | App consumindo a API | mobile |
| 13 | Modelo lógico e documentação do banco | banco |
| 14 | Stored procedures (`sp_CriarAgendamento`, `sp_AgendamentosPorBarbeiro`) | banco |
| 15 | Triggers (bloquear horário passado/ocupado; auditoria de status) | banco |
| 16 | Otimização (índices) e segurança (login SQL próprio, sem `sa`) | banco |
| 17 | Dockerfile da Api e da Web (compose com profile `app`) | devops |
| 18 | Pipeline CI no GitHub Actions | devops |
| 19 | Arquitetura em nuvem (Azure, só documental) | devops |
| 20 | Gerenciamento ágil (Scrum) | devops |

Vínculos "Blocked by" (campo Relationships): 3←2, 4←1, 6←1, 7←1,6, 8←7, 9←1, 10←1, 12←6,8,11, 13←1, 14←1, 15←1, 16←1, 17←1, 18←17, 19←17,18.
- **Pendente de confirmação:** o primeiro script criou esses vínculos errados (bug de indexação no `[ordered]`). O `corrigir-vinculos.ps1` ajusta tudo pro mapa acima, mas ainda não confirmei se o Leo rodou.
- API usada: `GET/POST repos/{repo}/issues/{n}/dependencies/blocked_by` e `DELETE .../blocked_by/{issue_id}`.

## Próximo passo
Fazer a issue #1 numa branch (ex: `setup/estrutura`):
1. Criar os projetos `src/BarberShop.Core`, `src/BarberShop.Web` e `src/BarberShop.Api`, mover os arquivos atuais e ajustar namespaces e referências. Criar a `barbearia-jlmgg.slnx` na raiz e decidir o que fazer com as `.slnx` antigas.
2. Migration `Inicial` + `Migrate()` na Api.
3. `docker-compose.yml`, `.env.example`, `.gitignore`, `.devcontainer/devcontainer.json`.
4. README com os dois fluxos: devcontainer e Visual Studio + `docker compose up db mail`.
5. Validar: build ok, site abre, Api sobe e cria o banco. Depois abrir PR pra revisão.
