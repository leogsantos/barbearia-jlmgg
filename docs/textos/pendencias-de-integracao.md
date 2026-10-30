# Pendências para integrar os textos das etapas 4 e 6

Registro de apoio editorial e técnico, separado do conteúdo acadêmico. Situação em 22/10/2026.

| Item | Responsabilidade | Evidência ou decisão pendente |
| --- | --- | --- |
| Contrato HTTP e `docs/api.md` — #6 | Leo e revisão conjunta com consumidores | As rotas, DTOs e erros descritos na etapa 4 refletem o código desta implementação. O contrato consolidado ainda precisa ser recebido e revisado; não foi considerado aprovado. Conferir especialmente nomes JSON, métodos, autorização, respostas 201/204, horário local de São Paulo e rejeição de propriedades desconhecidas. |
| Catálogos — #22 | Leo | Integrar os endpoints de serviços, categorias e barbeiros e conferir seus DTOs com o consumidor. O texto não apresenta esses endpoints como entregues nesta implementação. Os métodos legados de listagem da Web continuam restritos à interface existente. |
| OpenAPI e Swagger — #24 | Leo | Receber configuração do documento, interface e autenticação bearer; conferir as rotas efetivas. `AddEndpointsApiExplorer` sozinho não fornece uma interface Swagger. Não há captura real de Swagger produzida como evidência desta etapa. |
| Seed de desenvolvimento — #25 | Leo | Receber e validar o seed C# previsto, com usuários de desenvolvimento e hashes. Os dados isolados da suíte pertencem aos testes e não substituem o seed do colega. A conversão oportunista do legado depende de login válido e não significa que todas as contas existentes já foram convertidas. |
| Aplicação consumidora mobile | Colega responsável pelo mobile | Validar o consumo do contrato consolidado, armazenamento e envio do token, tratamento dos erros e datas. A existência da API não comprova execução ou integração do aplicativo mobile. |
| Hospedagem em nuvem | Responsável pela implantação | Conferir configuração externa, TLS, acesso ao banco e SMTP no ambiente escolhido. Nenhuma implantação em nuvem é afirmada pelos textos. |
| Evidências visuais | Integração com os colegas das respectivas entregas | Capturar somente telas reais do Swagger e das interfaces efetivamente executadas. As figuras presentes nos textos são diagramas técnicos elaborados a partir do código, sem substituir prints de funcionamento. |
| SMTP/Mailpit e SQL Server reais | Validação conjunta do ambiente | O cliente SMTP real foi exercitado contra um capturador local em loopback, sem Mailpit. A suíte também verificou ausência de alterações de modelo pendentes e geração de script de migrações idempotente sem abrir conexão SQL Server. Falta validar entrega ao Mailpit/servidor externo, execução das migrações, collation e bloqueios/concorrência no SQL Server real. Não estender a evidência do ambiente de testes a esses cenários. |
| Formatação e paginação | Montagem do relatório final | Os arquivos são textos Markdown, com aproximadamente 650 palavras por etapa. Arial 12 e espaçamento 1,5 devem ser aplicados no editor da entrega; figuras, margens e referências alteram a paginação. Não há garantia de duas páginas por arquivo. |

## Evidência de execução recebida

A execução da suíte revisada aprovou 100 testes: zero falhas e zero ignorados, em 31,567 segundos. A evidência entregue está em [testes.md](../evidencias/testes.md) e [backend.trx](../evidencias/backend.trx). A contagem inclui formatos HTTP 404/405/415, cliente SMTP com capturador local, coerência/geração de migrações sem conexão SQL Server e um fluxo com Kestrel por conexão TCP em loopback. Os novos cenários cobrem as correções de credencial concorrente, recuperação vinculada ao e-mail, preservação de histórico e validação decimal em pt-BR/en-US. O resultado quantitativo foi atualizado na etapa 4.

As etapas 4 e 6 podem ser incorporadas às seções correspondentes do relatório após a conferência do contrato e das evidências. Os textos representam a parcela técnica redigida; a entrega acadêmica de #29 ainda depende dos prints e da revisão conjunta. Não incluir este arquivo de pendências como desenvolvimento acadêmico nem transformar ações futuras em resultados realizados.
