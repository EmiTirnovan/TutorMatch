#!/bin/sh
set -eu

export OLLAMA_MODELS="${OLLAMA_MODELS:-/root/.ollama/models}"
PRELOAD_MODELS="${OLLAMA_PRELOAD_MODELS:-bge-m3 qwen3:4b-instruct}"
API_KEY="${OLLAMA_API_KEY:-}"

mkdir -p "$OLLAMA_MODELS"

NGINX_PID=""

if [ -n "$API_KEY" ]; then
    # Bind Ollama strictly to loopback and expose port 11434 only through the Bearer-token nginx guard.
    export OLLAMA_HOST="127.0.0.1:11435"
    cat > /etc/nginx/conf.d/default.conf <<EOF
server {
    listen 11434;
    server_name _;
    client_max_body_size 10m;

    location = / {
        default_type text/plain;
        return 200 "Ollama auth proxy is running\n";
    }

    location / {
        if (\$http_authorization != "Bearer ${API_KEY}") {
            return 401;
        }
        proxy_pass http://127.0.0.1:11435;
        proxy_http_version 1.1;
        proxy_set_header Host 127.0.0.1:11435;
        proxy_set_header Origin "";
        proxy_set_header Connection "";
        proxy_buffering off;
        proxy_connect_timeout 30s;
        proxy_send_timeout 300s;
        proxy_read_timeout 300s;
    }
}
EOF
    echo "[tutormatch-ollama] Starting Bearer-authenticated nginx proxy on 0.0.0.0:11434 -> 127.0.0.1:11435..."
    nginx -g "daemon off;" &
    NGINX_PID=$!
else
    export OLLAMA_HOST="${OLLAMA_HOST:-0.0.0.0:11434}"
fi

echo "[tutormatch-ollama] Starting Ollama server on ${OLLAMA_HOST} (models dir: ${OLLAMA_MODELS})..."
ollama serve &
SERVER_PID=$!

cleanup() {
    echo "[tutormatch-ollama] Shutting down Ollama server (PID ${SERVER_PID})..."
    kill -TERM "$SERVER_PID" 2>/dev/null || true
    if [ -n "$NGINX_PID" ]; then
        kill -TERM "$NGINX_PID" 2>/dev/null || true
    fi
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

# Pull missing models in the background so probes remain responsive
(
    for model in $PRELOAD_MODELS; do
        if ollama show "$model" >/dev/null 2>&1; then
            echo "[tutormatch-ollama] Model '${model}' already cached."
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
