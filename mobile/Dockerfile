# Etapa 1: compilar o app Flutter para a web.
# A versão do Flutter é a mesma do devcontainer (.devcontainer/post-create.sh).
FROM debian:bookworm-slim AS build
ARG FLUTTER_VERSION=3.47.8
RUN apt-get update -qq \
 && apt-get install -y -qq --no-install-recommends ca-certificates curl git unzip xz-utils zip \
 && rm -rf /var/lib/apt/lists/*
RUN git clone --depth 1 -b "$FLUTTER_VERSION" https://github.com/flutter/flutter.git /flutter
ENV PATH="/flutter/bin:$PATH"
RUN flutter config --no-analytics >/dev/null && flutter precache --web

WORKDIR /app
# pubspec primeiro: o pub get fica em cache enquanto as dependências não mudam.
COPY pubspec.yaml pubspec.lock ./
RUN flutter pub get
COPY . .
# API_URL=/ : o app chama a mesma origem, e o nginx encaminha /api para a Api.
RUN flutter build web --release --dart-define=API_URL=/

# Etapa 2: servir
FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/build/web /usr/share/nginx/html
EXPOSE 80
