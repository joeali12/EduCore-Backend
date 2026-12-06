#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export INTERNAL_API_KEY="${INTERNAL_API_KEY:-educore_ai_local_only}"
export AI_PROVIDER="${AI_PROVIDER:-ollama}"
export OLLAMA_BASE_URL="${OLLAMA_BASE_URL:-http://127.0.0.1:11434}"
PYTHON="${PYTHON:-}"
if [[ -z "$PYTHON" ]]; then
  if [[ -x ../EduCore-AI-Final/.venv/bin/python ]]; then
    PYTHON="../EduCore-AI-Final/.venv/bin/python"
  elif [[ -x "$HOME/code/EduCore-AI-Final/.venv/bin/python" ]]; then
    PYTHON="$HOME/code/EduCore-AI-Final/.venv/bin/python"
  elif [[ -x .venv/bin/python ]]; then
    PYTHON=".venv/bin/python"
  else
    echo "No venv with uvicorn found. Create .venv in educore-ai-service first." >&2
    exit 1
  fi
fi
exec "$PYTHON" -m uvicorn educore.main:app --host 127.0.0.1 --port 8000
