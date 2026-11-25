#!/usr/bin/env bash
# Sobe tudo, espera a API ficar pronta e abre o app, o site, o Swagger e o Mailpit.
# Uso (na pasta deploy): ./abrir.sh
set -euo pipefail
cd "$(dirname "$0")"
# Imagem velha roda migrations velhas; sem login/rede, segue com as locais.
docker compose pull || echo "Aviso: nao deu para baixar as imagens novas (docker login ghcr.io?). Usando as locais." >&2
docker compose up -d

echo "Esperando a API subir (a primeira vez cria o banco)..."
for i in $(seq 1 60); do
  curl -fs http://localhost:5174/health >/dev/null && break
  [ "$i" = 60 ] && { echo "A API não respondeu. Veja: docker compose logs api" >&2; exit 1; }
  sleep 3
done

abrir() { command -v xdg-open >/dev/null && xdg-open "$1" || open "$1"; }
for url in http://localhost:8080 http://localhost:5173 http://localhost:5174/swagger http://localhost:8025; do
  abrir "$url" >/dev/null 2>&1
done
