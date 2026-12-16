#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export INTERNAL_API_KEY="${INTERNAL_API_KEY:-educore_ai_local_only}"
export AI_PROVIDER="${AI_PROVIDER:-ollama}"
export OLLAMA_BASE_URL="${OLLAMA_BASE_URL:-http://127.0.0.1:11434}"
export OLLAMA_CHAT_MODEL="${OLLAMA_CHAT_MODEL:-gemma3:4b}"
export OLLAMA_VISION_MODEL="${OLLAMA_VISION_MODEL:-gemma3:4b}"
export OLLAMA_KEEP_ALIVE="${OLLAMA_KEEP_ALIVE:-60m}"
export OLLAMA_NUM_CTX="${OLLAMA_NUM_CTX:-4096}"
export NO_PROXY="127.0.0.1,localhost"
export PYTHONPATH="$(pwd):${PYTHONPATH:-}"
PYTHON="${PYTHON:-}"
if [[ -z "$PYTHON" ]]; then
  if [[ -x .venv/bin/python ]]; then
    PYTHON=".venv/bin/python"
  elif [[ -x ../EduCore-AI-Final/.venv/bin/python ]]; then
    PYTHON="../EduCore-AI-Final/.venv/bin/python"
  elif [[ -x "$HOME/code/EduCore-AI-Final/.venv/bin/python" ]]; then
    PYTHON="$HOME/code/EduCore-AI-Final/.venv/bin/python"
  else
    echo "No venv with uvicorn found. Create .venv in educore-ai-service first." >&2
    exit 1
  fi
fi
exec "$PYTHON" -m uvicorn educore.main:app --host 0.0.0.0 --port 8000
