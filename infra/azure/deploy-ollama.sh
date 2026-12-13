#!/usr/bin/env bash
# =============================================================================
# TutorMatch - Azure Container Apps Ollama AI Deployment Script (Issue #79)
# =============================================================================
# Deploys two dedicated, Bearer-token-authenticated Ollama Container Apps inside
# the same Azure Container Apps Environment as tutormatch-app (fully compatible
# with Azure Container Apps Express environments such as Austria East):
#   1. tutormatch-ollama       -> qwen3:4b-instruct (2.5 GB, AI Chat)
#   2. tutormatch-ollama-embed -> bge-m3            (1.2 GB, Semantic Search)
#
# Both endpoints enforce Authorization: Bearer <ollama-api-key> via nginx (HTTP 401
# to any unauthorized caller) and share the secret securely via Azure Container Apps
# Secrets with tutormatch-app over HTTPS.
#
# Usage (Azure Cloud Shell or local Bash with Azure CLI logged in):
#   chmod +x infra/azure/deploy-ollama.sh
#   ./infra/azure/deploy-ollama.sh
# =============================================================================
set -euo pipefail

RESOURCE_GROUP="${RESOURCE_GROUP:-rg-tutormatch}"
APP_NAME="${APP_NAME:-tutormatch-app}"
CHAT_APP_NAME="${CHAT_APP_NAME:-tutormatch-ollama}"
EMBED_APP_NAME="${EMBED_APP_NAME:-tutormatch-ollama-embed}"
OLLAMA_IMAGE="${OLLAMA_IMAGE:-ghcr.io/emitirnovan/tutormatch-ollama:latest}"
OLLAMA_CPU="${OLLAMA_CPU:-4.0}"
OLLAMA_MEMORY="${OLLAMA_MEMORY:-8.0Gi}"
OLLAMA_MIN_REPLICAS="${OLLAMA_MIN_REPLICAS:-1}"
OLLAMA_MAX_REPLICAS="${OLLAMA_MAX_REPLICAS:-1}"

echo "=== [1/5] Discovering Azure Container Apps Environment from ${APP_NAME} ==="
APP_JSON=$(az containerapp show --name "$APP_NAME" --resource-group "$RESOURCE_GROUP" -o json)
ENV_ID=$(echo "$APP_JSON" | python3 -c "import sys, json; print(json.load(sys.stdin)['properties']['managedEnvironmentId'])")
ENV_NAME="${ENV_ID##*/}"
APP_FQDN=$(echo "$APP_JSON" | python3 -c "import sys, json; print(json.load(sys.stdin)['properties']['configuration']['ingress']['fqdn'])")

echo "  Resource Group : $RESOURCE_GROUP"
echo "  ACA Environment: $ENV_NAME"
echo "  App Live URL   : https://$APP_FQDN"

echo "=== [2/5] Generating shared 256-bit Bearer API key (stored as ACA Secret) ==="
OLLAMA_API_KEY="${OLLAMA_API_KEY:-$(python3 -c 'import secrets; print(secrets.token_hex(32))')}"

deploy_ollama_app() {
    local name="$1"
    local model="$2"
    local parallel="$3"

    if az containerapp show --name "$name" --resource-group "$RESOURCE_GROUP" >/dev/null 2>&1; then
        echo "  Updating existing Container App '${name}' (model: ${model})..."
        az containerapp secret set \
            --name "$name" \
            --resource-group "$RESOURCE_GROUP" \
            --secrets "ollama-api-key=${OLLAMA_API_KEY}" \
            -o none
        az containerapp update \
            --name "$name" \
            --resource-group "$RESOURCE_GROUP" \
            --image "$OLLAMA_IMAGE" \
            --cpu "$OLLAMA_CPU" \
            --memory "$OLLAMA_MEMORY" \
            --min-replicas "$OLLAMA_MIN_REPLICAS" \
            --max-replicas "$OLLAMA_MAX_REPLICAS" \
            --set-env-vars \
                "OLLAMA_MODELS=/root/.ollama/models" \
                "OLLAMA_KEEP_ALIVE=30m" \
                "OLLAMA_MAX_LOADED_MODELS=1" \
                "OLLAMA_NUM_PARALLEL=${parallel}" \
                "OLLAMA_PRELOAD_MODELS=${model}" \
                "OLLAMA_API_KEY=secretref:ollama-api-key" \
            -o none
    else
        echo "  Creating new Container App '${name}' (model: ${model})..."
        az containerapp create \
            --name "$name" \
            --resource-group "$RESOURCE_GROUP" \
            --environment "$ENV_NAME" \
            --image "$OLLAMA_IMAGE" \
            --ingress external \
            --target-port 11434 \
            --transport http \
            --cpu "$OLLAMA_CPU" \
            --memory "$OLLAMA_MEMORY" \
            --min-replicas "$OLLAMA_MIN_REPLICAS" \
            --max-replicas "$OLLAMA_MAX_REPLICAS" \
            --secrets "ollama-api-key=${OLLAMA_API_KEY}" \
            --env-vars \
                "OLLAMA_MODELS=/root/.ollama/models" \
                "OLLAMA_KEEP_ALIVE=30m" \
                "OLLAMA_MAX_LOADED_MODELS=1" \
                "OLLAMA_NUM_PARALLEL=${parallel}" \
                "OLLAMA_PRELOAD_MODELS=${model}" \
                "OLLAMA_API_KEY=secretref:ollama-api-key" \
            -o none
    fi
}

echo "=== [3/5] Deploying authenticated Ollama AI containers ==="
deploy_ollama_app "$CHAT_APP_NAME" "qwen3:4b-instruct" "1"
deploy_ollama_app "$EMBED_APP_NAME" "bge-m3" "2"

CHAT_FQDN=$(az containerapp show --name "$CHAT_APP_NAME" --resource-group "$RESOURCE_GROUP" --query "properties.configuration.ingress.fqdn" -o tsv)
EMBED_FQDN=$(az containerapp show --name "$EMBED_APP_NAME" --resource-group "$RESOURCE_GROUP" --query "properties.configuration.ingress.fqdn" -o tsv)

echo "  Chat  Endpoint (401 without Bearer key): https://${CHAT_FQDN}/v1"
echo "  Embed Endpoint (401 without Bearer key): https://${EMBED_FQDN}"

echo "=== [4/5] Wiring '${APP_NAME}' secrets & environment variables ==="
az containerapp secret set \
    --name "$APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --secrets "ollama-api-key=${OLLAMA_API_KEY}" \
    -o none

az containerapp update \
    --name "$APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --set-env-vars \
        "Ollama__BaseUrl=https://${EMBED_FQDN}" \
        "Ollama__Model=bge-m3" \
        "Ollama__ApiKey=secretref:ollama-api-key" \
        "Ollama__TimeoutSeconds=60" \
        "Ollama__QueryTimeoutMilliseconds=8000" \
        "Ollama__BackfillMissingEmbeddingsOnStartup=true" \
        "TutorChat__BaseUrl=https://${CHAT_FQDN}/v1" \
        "TutorChat__Model=qwen3:4b-instruct" \
        "TutorChat__ApiKey=secretref:ollama-api-key" \
        "TutorChat__TimeoutSeconds=120" \
    -o none

echo "=== [5/5] Deployment complete! ==="
echo ""
echo "Wait ~20 seconds for models to finish pulling (~400 MB/s), then verify:"
echo "  curl -s https://${APP_FQDN}/health/ai"
echo ""
echo "Verify unauthorized requests are blocked with HTTP 401:"
echo "  curl -i https://${EMBED_FQDN}/api/tags | head -n 1"
