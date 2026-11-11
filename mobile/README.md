# App mobile (Flutter)

App da Barbearia JLMGG: login, cadastro, esqueci a senha, serviços, agendar horário e meus agendamentos. As telas seguem o protótipo do Figma ("PIM IV - Barbearia JLMGG - Protótipos", página `03 Mobile`).

## Modos de execução

| Modo | Como ligar | O que acontece |
|---|---|---|
| Exemplo | sem nada (padrão) | tudo vem de dados em memória (`MockRepository`) |
| Com API | `--dart-define=API_URL=http://localhost:5174` | login, cadastro, recuperação de senha, catálogo e agendamentos (criar, listar, alterar, cancelar) usam a API e o banco |

O token JWT fica só em memória: fechar o app pede login de novo. Um 401 com token (vencido) leva à tela de sessão expirada.

## Limitações conhecidas

- **Horários ocupados:** a API ainda não tem endpoint de horários ocupados. O app deixa escolher qualquer horário e mostra o erro "Horário indisponível" (409) ao confirmar.
- **Modo exemplo:** login aceita qualquer e-mail com senha de 4+ caracteres, o código de "esqueci a senha" é sempre `123456` e nada é gravado.
- **Sem cache offline** (decisão do grupo na #12): só refresh. Sem internet, a lista mostra a tela de erro com "Tentar de novo".
- **Descrição do serviço e especialidade do barbeiro** aparecem no Figma, mas a API não devolve esses campos; o app não os mostra.
- **Barra inferior com 3 abas** (Serviços, Agendamentos, Perfil). O Figma desenha 4 (com "Início"), mas o fluxo não tem tela de início.
- **Foto do serviço e do barbeiro** são placeholders (não existe imagem na API).
- **Só testado no navegador (Flutter Web)** e em testes automáticos. O emulador Android e o celular ainda não foram testados.
- **Flutter Web em modo de depuração (`flutter run -d web-server`) abre em branco** no devcontainer. Use o build de produção (`--release`) ou o Chrome no PC.

## Marcos da #12

| Marco | Situação |
|---|---|
| 1. Telas com dados de exemplo do contrato (`docs/api.md`) | feito |
| 2. Catálogo pela API (#22), pull-to-refresh e erro de API | feito (serviços, categorias e barbeiros) |
| 3. Login com token (#8) | feito |
| 4. Agendar, listar e cancelar pela API (#23) | feito |

## Estrutura

```
lib/
├── main.dart              # inicialização (pt_BR) e MaterialApp
├── theme.dart             # cores e fontes do Figma (Cores, Estilos)
├── models.dart            # modelos no formato do contrato (fromJson)
├── app_state.dart         # escolhe o repositório (exemplo ou API) e guarda o usuário
├── data/
│   ├── repository.dart        # interface BarbershopRepository
│   ├── mock_repository.dart   # dados de exemplo em memória
│   └── http_repository.dart   # API real (token JWT em memória)
├── screens/               # uma tela por arquivo (agendar_screens.dart tem os 4 passos)
└── widgets/               # botões, campos, avisos, estados de tela
```

## Como rodar

**Pelo PC (sem container).** PowerShell, na pasta `mobile/`:

```bash
flutter run -d chrome                                                    # só exemplo
flutter run -d chrome --dart-define=API_URL=http://localhost:5174        # tudo pela API
```

Para a API, suba antes `BarberShop.Api` (e o banco, `docker compose up -d db mail`). Em desenvolvimento ela libera CORS para o navegador.

**Emulador Android** (no PC, fora do container):

```bash
flutter emulators --launch Medium_Phone_API_37.0
flutter run --dart-define=API_URL=http://10.0.2.2:5174
```

**Celular na mesma rede:** `--dart-define=API_URL=http://IP-DO-PC:5174`.

| Onde o app roda | Endereço da API |
|---|---|
| Emulador Android | `http://10.0.2.2:5174` |
| Chrome / Web | `http://localhost:5174` |
| Celular na mesma rede | `http://IP-DO-PC:5174` |

O HTTP puro só é liberado no Android em **debug** (`android/app/src/debug/AndroidManifest.xml`); em release a API precisaria de HTTPS.

**No devcontainer** (sem hot reload, build de produção):

```bash
flutter run -d web-server --release --web-port 8080 --web-hostname 0.0.0.0 --dart-define=API_URL=http://localhost:5174
```

Depois abra `http://localhost:8080`. A API também precisa estar rodando no container (`dotnet run --project src/BarberShop.Api`).

```bash
flutter pub get
flutter analyze
flutter test
```

## Fontes e testes

- **Fontes** (Bebas Neue e DM Sans, licença OFL) ficam em `assets/fonts/`, para o app funcionar sem internet.
- `test/app_test.dart` percorre o login e o fluxo completo de agendamento com o `MockRepository`.
- `test/http_repository_test.dart` confere o `HttpRepository` com um cliente HTTP falso: formato do contrato, token no `Authorization`, nome/telefone no agendamento, cancelar (204), `preco` nulo, erro `{ "erro": ... }`, servidor fora do ar e 401.
- O `flutter test` usa uma fonte padrão; os testes carregam as fontes do app para o layout ser o real.
