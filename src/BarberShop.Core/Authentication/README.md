# Autenticação e recuperação

`IAuthService` é compartilhado pela API e pelo MVC. Senhas novas e senhas
redefinidas são armazenadas somente com `PasswordHasher<Usuario>` do ASP.NET
Core Identity. O cadastro público sempre cria o papel `Cliente`.

O banco antigo pode conter senhas em texto. Por compatibilidade, uma conta
legada é convertida para hash após um login correto; valores reconhecidos como
hash Identity nunca passam pela comparação legada. Isso não converte contas
que não voltarem a fazer login. Antes de usar uma base antiga fora do ambiente
de desenvolvimento, execute uma conversão controlada com backup ou obrigue a
recuperação de senha de todas as contas restantes e retire o caminho de
compatibilidade de `AutenticarAsync`. Não envie senhas antigas por e-mail e não
as registre em logs.

A conversão e o rehash fazem um `UPDATE` condicionado ao ID, à senha anterior
e à atividade da conta. Se uma redefinição trocar a credencial durante o cálculo
do hash, o login é recusado em vez de sobrescrever a senha nova. O valor original
do rastreador do EF também é sincronizado após essa atualização direta.

O pedido de recuperação não informa se o e-mail está cadastrado. O código
aleatório de seis dígitos é enviado exclusivamente por `IEmailSender`; a base
guarda somente seu hash com salt, data de criação e expiração. Ele expira em
15 minutos, é invalidado após cinco erros e só pode ser consumido uma vez.
Cada conta pode solicitar no máximo um código por minuto e cinco por hora.
Um pedido novo invalida o código anterior. `Versao` fornece concorrência
otimista e o índice único filtrado por `UtilizadoEmUtc IS NULL` impede dois
códigos ativos para a mesma conta. As alterações de senha e consumo são
persistidas no mesmo `SaveChangesAsync`.

O valor protegido inclui o e-mail normalizado de destino junto do código. Um
código enviado antes de mudar o endereço não recupera a conta pelo endereço
novo, inclusive se emissão e edição se cruzarem. A edição administrativa também
invalida os códigos pendentes ao mudar o e-mail ou desativar a conta.

`TimeProvider` controla o relógio para permitir testes determinísticos.
`IEmailSender` deve ser substituído por um capturador nos testes. Em
desenvolvimento, `SmtpEmailSender` pode usar Mailpit local em `localhost:1025`,
sem TLS; qualquer outro ambiente deve configurar o SMTP e TLS adequados. As
opções são `Smtp:Host`, `Porta`, `HabilitarSsl`, `Remetente`, `Usuario` e `Senha`.
Credenciais de SMTP pertencem aos segredos/variáveis de ambiente.

Cookies e JWT recebem `CredencialVersao`, uma impressão da credencial atual.
A validação da sessão compara essa impressão e o papel com o usuário ativo
do banco, invalidando sessões anteriores após alteração de senha ou papel.

As Views e os arquivos JavaScript existentes foram preservados. O backend
MVC agora exige `codigo` junto com `email` e `novaSenha` na redefinição;
o fluxo antigo que gerava/verificava código no navegador precisa ser
atualizado em uma tarefa de frontend antes de oferecer recuperação pela UI.
