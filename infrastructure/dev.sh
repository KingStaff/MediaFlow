#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if ! command -v dotnet >/dev/null && [[ -x /workspace/dotnet/dotnet ]]; then
 export PATH="/workspace/dotnet:$PATH" DOTNET_ROOT=/workspace/dotnet
 export HOME=/workspace/devhome
 mkdir -p "$HOME"
fi
for tool in dotnet docker ffprobe ffmpeg npm; do command -v "$tool" >/dev/null || { echo "Install $tool first"; exit 1; }; done
docker compose up -d db
until docker compose exec -T db pg_isready -U postgres >/dev/null; do sleep 1; done
web=frontend/mediaflow-web
if [[ ! -x "$web/node_modules/.bin/vite" || "$web/package-lock.json" -nt "$web/node_modules" ]]; then npm --prefix "$web" ci; fi
ASPNETCORE_ENVIRONMENT=Development dotnet run --project backend/src/MediaFlow.Api --urls http://127.0.0.1:5080 &
api=$!
trap 'kill "$api" 2>/dev/null || true' EXIT
until curl -fs http://127.0.0.1:5080/api/v1/health | grep -q '"database":true'; do kill -0 "$api"; sleep 1; done
npm --prefix "$web" run dev -- --strictPort
