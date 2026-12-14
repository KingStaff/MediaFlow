#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
web=frontend/mediaflow-web
npm --prefix "$web" ci
npm --prefix "$web" run check
npm --prefix "$web" run build
dotnet publish backend/src/MediaFlow.Api -c Release -o build/api
mkdir -p build/api/wwwroot
cp -R "$web/build/." build/api/wwwroot/
