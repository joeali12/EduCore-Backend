#!/usr/bin/env bash
set -euo pipefail

REPO_URL="${EDUCORE_REPO_URL:-https://github.com/joeali12/EduCore-Backend.git}"
REPO_BRANCH="${EDUCORE_REPO_BRANCH:-version-1}"
TARGET_DIR="${EDUCORE_DIR:-$PWD/EduCore-Backend}"

run_priv() {
  if [[ "${EUID:-$(id -u)}" -eq 0 ]]; then
    "$@"
  elif command -v sudo >/dev/null 2>&1; then
    sudo "$@"
  else
    echo "ERROR: root or sudo is required to install missing system packages." >&2
    exit 1
  fi
}

install_pkg() {
  if command -v apt-get >/dev/null 2>&1; then
    run_priv apt-get update -qq
    run_priv apt-get install -y -qq "$@"
  elif command -v dnf >/dev/null 2>&1; then
    run_priv dnf install -y -q "$@"
  elif command -v pacman >/dev/null 2>&1; then
    run_priv pacman -Sy --noconfirm --needed "$@"
  elif command -v brew >/dev/null 2>&1; then
    brew install "$@"
  else
    echo "ERROR: unsupported package manager. Please install: $*" >&2
    exit 1
  fi
}

echo "=========================================================="
echo " EduCore | VOLTIQ — All-in-One Installer & Launcher"
echo "=========================================================="

OS="$(uname -s)"

echo "==> [1/5] Checking base tools (git, curl, python3)..."
if [[ "$OS" == "Linux" ]]; then
  if command -v apt-get >/dev/null 2>&1; then
    missing=()
    command -v git >/dev/null 2>&1 || missing+=(git)
    command -v curl >/dev/null 2>&1 || missing+=(curl)
    command -v python3 >/dev/null 2>&1 || missing+=(python3)
    python3 -m venv --help >/dev/null 2>&1 || missing+=(python3-venv python3-pip)
    if [[ ${#missing[@]} -gt 0 ]]; then
      install_pkg "${missing[@]}"
    fi
  else
    missing=()
    command -v git >/dev/null 2>&1 || missing+=(git)
    command -v curl >/dev/null 2>&1 || missing+=(curl)
    command -v python3 >/dev/null 2>&1 || missing+=(python3)
    if [[ ${#missing[@]} -gt 0 ]]; then
      install_pkg "${missing[@]}"
    fi
  fi
elif [[ "$OS" == "Darwin" ]]; then
  if ! command -v brew >/dev/null 2>&1; then
    echo "ERROR: Homebrew is required on macOS (https://brew.sh)." >&2
    exit 1
  fi
  command -v git >/dev/null 2>&1 || brew install git
  command -v curl >/dev/null 2>&1 || brew install curl
  command -v python3 >/dev/null 2>&1 || brew install python@3.12
else
  echo "ERROR: unsupported OS '$OS'." >&2
  exit 1
fi

echo "==> [2/5] Checking Docker & Docker Compose..."
if ! command -v docker >/dev/null 2>&1; then
  if [[ "$OS" == "Linux" ]]; then
    curl -fsSL https://get.docker.com | run_priv sh
  else
    brew install --cask docker
    open -a Docker || true
  fi
fi

if [[ "$OS" == "Linux" ]]; then
  if command -v systemctl >/dev/null 2>&1; then
    run_priv systemctl enable --now docker || systemctl --user start docker-desktop || true
  fi
  if ! id -nG "${USER:-$(whoami)}" | grep -qw docker 2>/dev/null; then
    run_priv usermod -aG docker "${USER:-$(whoami)}" || true
  fi
elif [[ "$OS" == "Darwin" ]]; then
  open -a Docker >/dev/null 2>&1 || true
fi

echo "==> [3/5] Checking Ollama (for Volt IQ local AI)..."
if ! command -v ollama >/dev/null 2>&1; then
  if [[ "$OS" == "Linux" ]]; then
    curl -fsSL https://ollama.com/install.sh | sh
  else
    brew install ollama
  fi
fi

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
fi

echo "==> [4/5] Fetching EduCore-Backend ($REPO_BRANCH)..."
if [[ -d "$TARGET_DIR/.git" ]]; then
  git -C "$TARGET_DIR" fetch origin "$REPO_BRANCH"
  git -C "$TARGET_DIR" checkout "$REPO_BRANCH"
  git -C "$TARGET_DIR" pull --ff-only origin "$REPO_BRANCH"
else
  git clone -b "$REPO_BRANCH" "$REPO_URL" "$TARGET_DIR"
fi

echo "==> [5/5] Launching full EduCore | VOLTIQ stack..."
cd "$TARGET_DIR"
chmod +x start-demo.sh educore-ai-service/run-s2s.sh

if docker info >/dev/null 2>&1; then
  exec ./start-demo.sh "$@"
elif command -v sg >/dev/null 2>&1 && getent group docker >/dev/null 2>&1; then
  exec sg docker -c "./start-demo.sh $*"
else
  echo "!! Docker daemon needs group refresh or Docker Desktop running."
  echo "   Run 'newgrp docker && cd $TARGET_DIR && ./start-demo.sh'"
  exit 1
fi
