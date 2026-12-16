#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT_DIR"

RESTORE_DB="false"
for arg in "$@"; do
  if [[ "$arg" == "--restore-db" ]]; then
    RESTORE_DB="true"
  fi
done

echo "==> [1/4] Checking for conflicting containers from other folders (volumes are preserved)..."
for cname in educore-postgres educore-s3mock educore-api educore-worker educore-web; do
  if docker container inspect "$cname" >/dev/null 2>&1; then
    owner_dir="$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project.working_dir" }}' "$cname" 2>/dev/null || true)"
    if [[ "$owner_dir" != "$ROOT_DIR" ]]; then
      echo "    Removing container '$cname' from another compose folder ($owner_dir)..."
      docker rm -f "$cname" >/dev/null
    fi
  fi
done

echo "==> Starting PostgreSQL & S3 storage..."
docker compose up -d postgres s3mock createbucket

echo "==> Waiting for educore-postgres healthcheck..."
for i in $(seq 1 30); do
  if docker exec educore-postgres pg_isready -U postgres -d educore >/dev/null 2>&1; then
    break
  fi
  sleep 1
done

HAS_TABLES="$(docker exec educore-postgres psql -U postgres -d educore -tAc "SELECT to_regclass('identity.users') IS NOT NULL;" 2>/dev/null || echo "f")"

if [[ "$HAS_TABLES" != "t" || "$RESTORE_DB" == "true" ]]; then
  if [[ "$HAS_TABLES" != "t" ]]; then
    echo "==> [2/4] Fresh database detected: running EF Core migrations..."
    docker compose --profile setup run --rm migrate
  fi

  if [[ -f "$ROOT_DIR/db/demo-snapshot.sql" ]]; then
    echo "==> Restoring exact demo database snapshot (db/demo-snapshot.sql)..."
    docker exec -i educore-postgres psql -U postgres -d educore -v ON_ERROR_STOP=1 < "$ROOT_DIR/db/demo-snapshot.sql" >/dev/null
  fi

  echo "==> Applying PostgreSQL roles & RLS policies..."
  docker exec -i educore-postgres psql -U educore_migrator -d educore -v ON_ERROR_STOP=1 < "$ROOT_DIR/db/roles.sql" >/dev/null
  docker exec -i educore-postgres psql -U educore_migrator -d educore -v ON_ERROR_STOP=1 < "$ROOT_DIR/db/rls.sql" >/dev/null
else
  echo "==> [2/4] Existing database detected (pass --restore-db to reset to demo snapshot)."
fi

echo "==> [3/4] Building & starting API, Worker, and Web containers..."
docker compose up --build -d api worker web

echo "==> [4/4] Setting up Volt IQ local AI engine (educore-ai-service on :8000)..."
if command -v ollama >/dev/null 2>&1; then
  if ! curl -fsS http://127.0.0.1:11434/api/tags >/dev/null 2>&1; then
    echo "==> Starting Ollama server..."
    nohup ollama serve > /tmp/educore-ollama.log 2>&1 &
    for i in $(seq 1 20); do
      if curl -fsS http://127.0.0.1:11434/api/tags >/dev/null 2>&1; then
        break
      fi
      sleep 1
    done
  fi
  if ! ollama list 2>/dev/null | grep -q "gemma3:4b"; then
    echo "==> Pulling gemma3:4b model for Volt IQ..."
    ollama pull gemma3:4b
  fi
else
  echo "!! WARNING: Ollama not found. Install Ollama (https://ollama.com) and run 'ollama pull gemma3:4b' for Volt IQ."
fi

AI_DIR="$ROOT_DIR/educore-ai-service"
if [[ -d "$AI_DIR" ]]; then
  if [[ ! -x "$AI_DIR/.venv/bin/python" && ! -x "$HOME/code/EduCore-AI-Final/.venv/bin/python" ]]; then
    if command -v python3 >/dev/null 2>&1; then
      echo "==> Creating Python virtualenv in educore-ai-service/.venv..."
      python3 -m venv "$AI_DIR/.venv"
      "$AI_DIR/.venv/bin/pip" install --upgrade pip >/dev/null
      "$AI_DIR/.venv/bin/pip" install -e "$AI_DIR"
    fi
  fi

  if command -v ss >/dev/null 2>&1 && ss -ltn | grep -q ":8000 "; then
    echo "==> Volt IQ AI service already listening on port 8000."
  else
    echo "==> Starting Volt IQ S2S daemon on port 8000 (logs: /tmp/educore-ai.log)..."
    nohup bash "$AI_DIR/run-s2s.sh" > /tmp/educore-ai.log 2>&1 &
  fi
fi

echo ""
echo "=========================================================="
echo " EduCore | VOLTIQ Demo is ready!"
echo " Web UI : http://localhost:5173"
echo " API    : http://localhost:8082"
echo " VoltIQ : http://localhost:8000"
echo "=========================================================="
