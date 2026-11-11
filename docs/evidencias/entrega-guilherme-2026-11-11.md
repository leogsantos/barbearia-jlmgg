# Entregas de Guilherme — 11/11/2026

Revisão das oito issues atribuídas a `GuilhermeAraujoDeCastro`, a partir da main que recebeu o PR #34. As issues #8, #23, #26, #27 e #29 já estavam encerradas; #7, #9 e #10 estavam abertas no início desta revisão.

| Issue | Implementação e conferência |
| --- | --- |
| #7 — Criar API REST | Catálogos e Swagger do grupo integrados. Controllers próprios documentam os DTOs e códigos reais. `docs/api.md` passa a apontar para o Swagger, conforme a #6. O app pode omitir nome/telefone na reserva; o Core completa pelo perfil, preservando contatos explícitos dos clientes existentes. |
| #8 — Autenticação JWT | Mantidos assinatura, validade, validação da conta e acesso por perfil. Login e consulta protegida executados pelo Swagger com Authorize. O telefone no DTO de usuário é compatível com a integração mobile recebida da main. |
| #9 — Senha e recuperação | Removida a simulação da tela. O pedido envia e-mail real; a redefinição envia o código informado junto com a senha. O servidor continua validando quinze minutos, tentativas e uso único. A resposta não informa se a conta existe. |
| #10 — Arquitetura em camadas | Agenda continua em `IAgendamentoService`. O cancelamento legado da Home agora persiste pelo Core e exige antifalsificação. Edição/exclusão de usuários delegam ao `AdministracaoService`; regras de e-mail, recuperação e histórico saíram do controller. EF Core direto nos serviços permanece como decisão de acesso a dados, descrita na etapa 6. |
| #23 — Agendamentos | Criar, consultar, remarcar e cancelar, preço/status no servidor e isolamento por proprietário foram conferidos novamente. O teste SQL foi ampliado com contatos omitidos, edição e tentativas de outro cliente. |
| #26 — Gestão Web | Visitante vai ao login; cliente recebe acesso negado; Admin abre a gestão. O formulário de edição agora só permite os campos editáveis: não pede senha nem envia perfil/data de cadastro. Isso elimina o bloqueio de validação observado no navegador. |
| #27 — Texto de arquitetura | Texto e diagrama aprovados no PR #34. A decisão de usar EF Core diretamente continua válida; o quadro de integração foi atualizado. |
| #29 — Texto da aplicação Web | Texto aprovado no PR #34. Guia do backend e quadro de integração atualizados para refletir recuperação real e Swagger integrado. |

## Validação

- Build da solução: zero erros. Avisos de dependências de scaffolding, referências redundantes e analisadores de testes permanecem registrados pelo build.
- Suíte .NET: **136 aprovados, zero falhas, zero ignorados**, incluindo SQL Server LocalDB com as duas triggers ativas e o índice da agenda. As oito migrations foram aplicadas em um banco novo exclusivo de QA.
- JavaScript: **10 aprovados** pelo runner nativo do Node. Cobrem código real no pedido, erros HTTP/rede, reenvio, validações e cliques repetidos.
- Modelo EF: `has-pending-model-changes` sem pendência.
- Mailpit: mensagem recebida após o pedido pela tela. Na confirmação HTTP real, código ausente/incorreto foi rejeitado, código correto redefiniu a senha e a repetição foi negada. Senha antiga e JWT anterior foram revogados; a nova senha autenticou no navegador. O banco guardou hash ASP.NET, sem senha em texto.
- Navegador: recuperação até a etapa de nova senha; login após a redefinição; criação, remarcação e cancelamento de reserva; permissões de visitante/cliente/Admin; gravação da edição administrativa; login e consulta autenticada pelo Swagger. Sem erros ou avisos de console nesses fluxos. A confirmação da nova senha foi exercitada por HTTP, e o JavaScript completo foi coberto pelos testes controlados.

Os relatórios TRX, logs e capturas ficaram locais; não contêm artefatos gerados novos no repositório. Os resumos de outubro continuam como histórico das execuções anteriores.

## Limites preservados

Esta entrega não modifica Flutter, Docker, CI, migrations, procedures ou triggers dos colegas. O review aprovado do PR #34 separou as divergências de SQL: reaproveitamento de horário cancelado (#37), status inicial da procedure (#38), fuso da trigger e criação do usuário restrito (#40). A aprovação final do contrato e do novo PR cabe ao responsável pela revisão; a implementação não declara resolvidas essas tarefas do banco.
