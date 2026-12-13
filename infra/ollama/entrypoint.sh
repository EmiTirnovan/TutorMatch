#!/bin/sh
set -eu

export OLLAMA_HOST="${OLLAMA_HOST:-0.0.0.0:11434}"
export OLLAMA_MODELS="${OLLAMA_MODELS:-/root/.ollama/models}"
PRELOAD_MODELS="${OLLAMA_PRELOAD_MODELS:-bge-m3 qwen3:4b-instruct}"

mkdir -p "$OLLAMA_MODELS"

echo "[tutormatch-ollama] Starting Ollama server on ${OLLAMA_HOST} (models dir: ${OLLAMA_MODELS})..."
ollama serve &
SERVER_PID=$!

cleanup() {
    echo "[tutormatch-ollama] Shutting down Ollama server (PID ${SERVER_PID})..."
    kill -TERM "$SERVER_PID" 2>/dev/null || true
    wait "$SERVER_PID" 2>/dev/null || true
}
trap cleanup TERM INT

# Wait for the local Ollama API to accept connections
ATTEMPTS=0
MAX_ATTEMPTS=60
until ollama list >/dev/null 2>&1; do
    ATTEMPTS=$((ATTEMPTS + 1))
    if [ "$ATTEMPTS" -ge "$MAX_ATTEMPTS" ]; then
        echo "[tutormatch-ollama] ERROR: Ollama server did not become ready in time." >&2
        exit 1
    fi
    sleep 1
done

echo "[tutormatch-ollama] Ollama server is ready. Ensuring required models are present: ${PRELOAD_MODELS}"

# Pull missing models into the persistent volume in the background so probes remain responsive
(
    for model in $PRELOAD_MODELS; do
        if ollama show "$model" >/dev/null 2>&1; then
            echo "[tutormatch-ollama] Model '${model}' already cached on persistent storage."
        else
            echo "[tutormatch-ollama] Pulling model '${model}'..."
            if ollama pull "$model"; then
                echo "[tutormatch-ollama] Successfully pulled '${model}'."
            else
                echo "[tutormatch-ollama] WARNING: Failed to pull '${model}'. Will retry on next restart." >&2
            fi
        fi
    done
    echo "[tutormatch-ollama] Model preload pass complete."
) &

wait "$SERVER_PID"
