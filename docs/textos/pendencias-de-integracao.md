# Integração das etapas 4 e 6

Atualizado em 11/11/2026, após o merge do PR #34. Os textos das issues #27 e #29 foram aprovados pelo grupo. Este arquivo serve de apoio à montagem final do trabalho.

| Item | Situação |
| --- | --- |
| Contrato HTTP | O [guia da API](../api.md) aponta para o Swagger, conforme a transição prevista na #6. O responsável pelo mobile deve conferir o consumo das respostas documentadas. |
| Catálogos e Swagger | As entregas #22 e #24 estão integradas à main. A API publica os catálogos e permite autorizar chamadas com JWT no Swagger. |
| Seed | A inicialização de desenvolvimento usa o seed C# do grupo. A senha do Admin vem de configuração externa e é armazenada com hash. |
| Recuperação pela Web | A tela solicita código por e-mail e envia `email`, `codigo` e `novaSenha` ao Core. A confirmação final ocorre no servidor. |
| Usuário SQL restrito | O repositório contém script de provisionamento, role de privilégios mínimos e teste de integração para `barber_app_user`; a validação contra SQL Server ainda está pendente. Até o teste ponta a ponta ser executado em banco descartável, não afirmar que a implantação funciona sem `sa`; tratar a ativação do login restrito como melhoria futura. |
| SQL do grupo | As divergências de status inicial, fuso e reaproveitamento de horário cancelado permanecem com o responsável pelo banco, conforme o review aprovado do PR #34. As issues #37 e #38 tratam do horário e do status. |
| Aplicativo e hospedagem | A entrega de Guilherme não altera Flutter nem realiza implantação. A existência da API não substitui a validação do aplicativo e do ambiente de hospedagem pelos responsáveis. |
| Documento final | Incorporar os textos, diagramas e capturas reais no documento do grupo. A paginação depende das margens, fontes e espaçamento escolhidos na montagem. |

As evidências de testes ficam em [docs/evidencias](../evidencias). Os resumos de outubro descrevem o estado daquela data; os relatórios TRX gerados continuam fora do Git.
