# Copilot Instructions — Barbearia JLMGG (PIM IV UNIP)

## Visão geral

Sistema acadêmico para uma barbearia fictícia: site (Razor), API REST e app mobile (Flutter) sobre o mesmo banco.
Roda em **localhost** e em Docker; não há publicação real (a nuvem é só planejamento no texto).
Prioridade: código simples, legível e que demonstre os conceitos exigidos pelas disciplinas.

## Stack

| Camada | Tecnologia |
|---|---|
| Site | ASP.NET Core MVC (.NET 10), Razor Views, Bootstrap 5, jQuery, autenticação por cookie |
| API | ASP.NET Core Web API (.NET 10), JWT, Swagger |
| Mobile | Flutter (`mobile/`), consome a API |
| Banco | SQL Server em Docker, schema via Migrations do EF Core |
| ORM | Entity Framework Core |
| Infra | Docker Compose (`db`, `mail`), GitHub Actions, Mailpit para e-mails de teste |

## Estrutura do projeto

```
barbearia-jlmgg/
├── barbearia-jlmgg.slnx
├── src/
│   ├── BarberShop.Core/   # Models, AppDbContext, Migrations, serviços (regras de negócio)
│   ├── BarberShop.Web/    # MVC/Razor
│   └── BarberShop.Api/    # API REST
├── mobile/                # app Flutter
├── docs/api.md            # contrato da API (o Swagger vira a referência depois)
├── db/seeds/
├── docker-compose.yml
└── .devcontainer/
```

Web e Api referenciam o Core. Regras de negócio ficam em serviços do Core, não nos controllers.

## Modelos de domínio

Em `src/BarberShop.Core/Models/`, namespace `BarberShop.Models`. POCOs com DataAnnotations.

| Classe | Observações |
|---|---|
| `Usuario` | `TipoUsuario`: `"Cliente"` ou `"Admin"` |
| `Barbeiro` | `Telefone` e `Email` nullable |
| `CategoriaServico` | Tem `ICollection<Servico> Servicos` |
| `Servico` | `Preco` nullable = "A consultar" |
| `Agendamento` | FK para `Usuario`, `Barbeiro`, `Servico`; status `Confirmado`, `Cancelado`, `Concluido` |

## Logger

`AppLogger` em `src/BarberShop.Core/Utils/AppLogger.cs` (`BarberShop.Utils`). Estática, thread-safe, gera `logs/app-YYYY-MM-DD.log`.
Use em todo `catch` de operação com banco, I/O ou lógica crítica. Nunca `Console.WriteLine`. **Nunca logue senha, token ou connection string.**

## Requisitos acadêmicos

- `try-catch-finally` em operações com banco e I/O
- Comentários só onde o "porquê" não é óbvio
- Encapsulamento, herança e polimorfismo visíveis no código
- Controllers finos; regras no Core
- Senhas com hash (`PasswordHasher<Usuario>`), nunca em texto puro

## Convenções

- PascalCase para classes, métodos, propriedades, tabelas e colunas; camelCase para locais e parâmetros
- Prefixo `I` em interfaces; sufixos `Controller`, `Service`, `ViewModel`, `Dto`
- Nomes de domínio em português; infraestrutura e comentários em inglês
- Sem lógica de negócio em views
- API devolve DTOs, nunca entidades do banco

## Banco e configuração

- SQL Server (`localhost,1433`), banco `BarbeariaJLMGG`; schema só por migrations (`src/BarberShop.Core/Migrations`)
- `decimal?` em `Preco`/`ValorTotal`: `NULL` = "A consultar"
- Segredos fora do Git: `.env` (Docker) e user-secrets (connection string e chave do JWT). Variáveis novas entram no `.env.example`

## O que não fazer

- Abstrações desnecessárias (generic repository, mediator, CQRS)
- Segredos ou senhas no código, em `appsettings.json` ou em logs
- Commitar `logs/`, `.env`, `appsettings.Development.json` ou `*.bak`
- Mexer na API sem atualizar `docs/api.md` (ou o Swagger, quando ele for a referência)
