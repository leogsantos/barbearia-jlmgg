# Rodar a Barbearia JLMGG com Docker (sem compilar nada)

Este guia sobe o sistema inteiro no seu computador usando as imagens prontas do GitHub Packages. Você **não precisa** instalar .NET, Flutter, SQL Server nem nenhuma ferramenta de desenvolvimento. Só o Docker.

O que sobe:

| Serviço | O que é | Endereço |
|---|---|---|
| `mobile` | App do cliente (Flutter, abre no navegador) | http://localhost:8080 |
| `web` | Site administrativo (ASP.NET) | http://localhost:5173 |
| `api` | API REST + documentação Swagger | http://localhost:5174/swagger |
| `mail` | Caixa de e-mails de teste (Mailpit) | http://localhost:8025 |
| `db` | Banco SQL Server (já vem dentro de um container) | só uso interno, sem porta no seu PC |

O banco é criado e populado sozinho na primeira subida (categorias, serviços, barbeiros e o usuário admin).

## Antes de começar

- **Conta no GitHub com acesso ao repositório** `leogsantos/barbearia-jlmgg`. As imagens são privadas: só baixa quem é colaborador do repositório. Se o link do repositório der "404", peça o convite ao dono.
- **Cerca de 4 GB livres em disco** (as imagens somam ~3,4 GB) e **8 GB de RAM** no computador (o SQL Server é pesado).
- **Portas livres**: 5173, 5174, 8080 e 8025. Se algum programa já usa uma delas, o Docker avisa na hora de subir (veja "Problemas comuns").
- **Windows 10/11 (64 bits).**

## Passo 1: instalar o Docker

1. Baixe o **Docker Desktop** em https://www.docker.com/products/docker-desktop/ e execute o instalador.
2. Mantenha marcada a opção **Use WSL 2** (é o padrão). Se o instalador pedir, aceite instalar/atualizar o WSL e **reinicie o computador**.
3. Abra o Docker Desktop pelo menu Iniciar e espere o ícone da baleia, na barra de tarefas, ficar estável (rodando). Na primeira vez ele pede para aceitar os termos de uso.
4. Se aparecer erro de virtualização, ela está desligada na BIOS (procure por "Intel VT-x" ou "AMD-V"/"SVM Mode" e ative) ou o Windows está sem o recurso "Plataforma de Máquina Virtual".

> O Docker Desktop tem licença paga para empresas grandes. Para uso pessoal, estudo ou trabalho acadêmico, é gratuito.

### Conferir a instalação

Abra o **PowerShell** (menu Iniciar > digite `PowerShell`) e rode:

```powershell
docker --version
docker compose version
```

Os dois devem mostrar uma versão (ex.: `Docker version 29.x`). Se aparecer "comando não encontrado", feche e abra o terminal de novo; se persistir, o Docker não foi instalado direito. Confira também se o Docker Desktop está **aberto**: sem ele, os comandos falham com "cannot connect to the Docker daemon".

## Passo 2: gerar um token no GitHub

O Docker precisa provar que você tem acesso ao repositório para baixar as imagens privadas. Isso é feito com um **token** (uma senha de uso restrito).

1. Entre no GitHub e abra https://github.com/settings/tokens/new (Settings > Developer settings > Personal access tokens > **Tokens (classic)** > Generate new token (classic)).
2. Em **Note**, escreva algo como `docker barbearia`. Em **Expiration**, escolha um prazo (ex.: 30 dias).
3. Marque o escopo **`read:packages`**. Se o login ou o download der `denied` mesmo assim, gere outro token marcando também **`repo`**.
4. Clique em **Generate token** e **copie o token agora** (começa com `ghp_`). Ele não aparece de novo; se perder, gere outro.

> O GitHub Container Registry só aceita token **classic**. Tokens "fine-grained" não funcionam para isso.
>
> Trate o token como senha: não envie em chat, não grave em arquivo do projeto, não faça commit.

## Passo 3: entrar no registro de imagens

No terminal:

```powershell
docker login ghcr.io -u SEU_USUARIO_GITHUB
```

Troque `SEU_USUARIO_GITHUB` pelo seu nome de usuário do GitHub (o do endereço do seu perfil, sem o `@`). Quando pedir **Password**, cole o token e dê Enter. O terminal **não mostra nada** enquanto você cola (é normal).

Resultado esperado: `Login Succeeded`.

Se aparecer `unauthorized` ou `denied`: usuário digitado errado, token sem o escopo certo/expirado, ou sua conta ainda não tem acesso ao repositório.

## Passo 4: baixar os arquivos de configuração

Você só precisa da pasta `deploy` do repositório (ela contém o `docker-compose.yml`, que diz ao Docker o que subir).

**Jeito mais simples (sem instalar nada):**

1. Abra https://github.com/leogsantos/barbearia-jlmgg (logado).
2. Clique em **Code** > **Download ZIP**.
3. Extraia o ZIP. Dentro, abra a pasta `deploy`.

**Alternativa com Git** (se você já usa Git; precisa de acesso ao repositório):

```powershell
git clone https://github.com/leogsantos/barbearia-jlmgg.git
cd barbearia-jlmgg/deploy
```

Para abrir o PowerShell já na pasta certa: com a pasta `deploy` aberta no Explorador de Arquivos, clique na barra de endereço, digite `powershell` e Enter.

## Passo 5: subir tudo

Com o terminal **dentro da pasta `deploy`**:

```powershell
docker compose up -d
```

Na primeira vez ele baixa ~3,4 GB (pode levar vários minutos, dependendo da internet) e cria os containers. O `-d` devolve o terminal assim que terminar de subir.

Quando terminar, confira:

```powershell
docker compose ps
```

Todos (`db`, `mail`, `api`, `web`, `mobile`) devem estar `Up`, e o `db` como `healthy`. A Api leva de 20 a 60 segundos a mais para criar o banco na primeira vez; confirme que ela está pronta:

```powershell
curl http://localhost:5174/health
```

Resposta `{"status":"ok"}` = pronta. (No PowerShell antigo, `curl` pode se comportar diferente; basta abrir http://localhost:5174/health no navegador.)

**Atalho:** em vez de `docker compose up -d`, o script `abrir.ps1` cria `deploy/.env` se necessário e gera automaticamente uma senha aleatória local para `BARBER_APP_PASSWORD` quando ela estiver vazia. Depois baixa as imagens mais novas (se o download falhar, avisa e usa as locais), sobe os containers, espera a Api ficar pronta e abre as quatro páginas no navegador. O `.env` é ignorado pelo Git; os demais valores continuam sendo os padrões de demonstração do Compose.

```powershell
.\abrir.ps1
```

Se o Windows bloquear a execução do script: `powershell -ExecutionPolicy Bypass -File .\abrir.ps1`.

## Passo 6: usar e testar

Abra no navegador:

- **App do cliente:** http://localhost:8080. Dá para criar uma conta, ver serviços e barbeiros e agendar.
- **Site administrativo:** http://localhost:5173. Login do admin de demonstração: `admin@barbeariajlmgg.com` / `Admin#Demo123`.
- **Swagger (API):** http://localhost:5174/swagger. Dá para testar os endpoints direto na página. Para os que exigem login, faça `POST /api/auth/login`, copie o `token` da resposta, clique em **Authorize** (cadeado) e cole o token.
- **E-mails:** http://localhost:8025. O "esqueci minha senha" não envia e-mail de verdade: o código cai aqui.

As senhas deste guia são **só de demonstração**, para uso local. Nunca use esses valores em um ambiente real.

## Comandos do dia a dia

Sempre dentro da pasta `deploy`:

| O que fazer | Comando |
|---|---|
| Ver se está tudo rodando | `docker compose ps` |
| Ver o log de um serviço | `docker compose logs api` (ou `web`, `db`...) |
| Parar (mantém os dados) | `docker compose down` |
| Subir de novo | `docker compose up -d` |
| Atualizar para as imagens mais novas | `docker compose pull` e depois `docker compose up -d` |
| **Apagar tudo, inclusive o banco** (volta ao zero) | `docker compose down -v` |

Para usar uma versão exata em vez da última (a tag `sha-xxxxxxx` aparece na página do pacote no GitHub):

```powershell
$env:TAG = "sha-abc1234"; docker compose up -d
```

## Trocar senhas ou versão (opcional)

Para personalizar os demais valores, copie `.env.example` para `.env` (na mesma pasta) e edite. O `abrir.ps1` mantém qualquer `BARBER_APP_PASSWORD` que já esteja preenchida e só gera uma senha quando ela estiver vazia. Sem o `.env`, valem os valores de demonstração do Compose.

```powershell
Copy-Item .env.example .env
```

Depois de editar, rode `docker compose down -v` e `docker compose up -d` (a senha do banco só vale na criação dele).

## Problemas comuns

| Sintoma | Causa e solução |
|---|---|
| `Cannot connect to the Docker daemon` / `error during connect` | O Docker Desktop não está aberto. Abra e espere o ícone ficar estável. |
| `unauthorized` ou `denied` ao baixar | Login não feito, token expirado/sem escopo, ou sem acesso ao repositório. Refaça o Passo 2 e o Passo 3. |
| `port is already allocated` / `address already in use` | Outro programa usa 5173, 5174, 8080 ou 8025. Feche-o, ou rode `docker compose down` se for uma subida anterior. |
| Site/Swagger não abre logo após o `up` | A Api ainda está criando o banco. Espere 1 minuto e veja `docker compose logs api`. |
| Container `db` reiniciando ou `unhealthy` | Pouca memória. Feche outros programas; no Docker Desktop, em Settings > Resources, dê pelo menos 4 GB. |
| Senha do admin ou do banco "não funciona" depois de trocar o `.env` | O banco antigo ainda existe com a senha velha. Rode `docker compose down -v` e suba de novo. |

## Como isso funciona (resumo)

O `docker-compose.yml` desta pasta lista os 5 serviços. As imagens `api`, `web` e `mobile` são geradas automaticamente a cada atualização da branch `main` e ficam em `ghcr.io/leogsantos/barbearia-jlmgg/`. O banco e o Mailpit usam imagens públicas. O app mobile roda como site (nginx) e encaminha as chamadas `/api/` para a Api, por isso o app só precisa do endereço `localhost:8080`.

Para desenvolver (alterar o código), veja o [README principal](../README.md).
