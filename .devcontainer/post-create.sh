#!/usr/bin/env bash
set -euo pipefail

# Versão do Flutter do grupo: mude aqui e reconstrua o container
FLUTTER_VERSION=3.47.8
FLUTTER_DIR="$HOME/flutter"

dotnet tool restore

sudo apt-get update -qq
sudo apt-get install -y -qq --no-install-recommends unzip xz-utils zip libglu1-mesa

# volumes nomeados nascem como root
sudo chown -R "$(id -u):$(id -g)" "$FLUTTER_DIR" "$HOME/.pub-cache"
git config --global --add safe.directory "$FLUTTER_DIR"

if [ ! -d "$FLUTTER_DIR/.git" ]; then
  git clone --depth 1 -b "$FLUTTER_VERSION" https://github.com/flutter/flutter.git "$FLUTTER_DIR"
elif [ "$(git -C "$FLUTTER_DIR" describe --tags 2>/dev/null)" != "$FLUTTER_VERSION" ]; then
  git -C "$FLUTTER_DIR" fetch --depth 1 origin tag "$FLUTTER_VERSION"
  git -C "$FLUTTER_DIR" checkout -q "$FLUTTER_VERSION"
fi

export PATH="$FLUTTER_DIR/bin:$PATH"
flutter config --no-analytics >/dev/null
dart --disable-analytics >/dev/null
flutter precache --web
flutter --version
