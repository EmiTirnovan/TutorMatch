#!/usr/bin/env bash
# =============================================================================
# TutorMatch - Azure Container Apps Ollama AI Provisioning Script (Issue #79)
# =============================================================================
# Provisions an internal-only Ollama Container App (bge-m3 + qwen3:4b-instruct)
# with persistent Azure Files storage in the same ACA Environment as tutormatch-app,
# then wires tutormatch-app environment variables to use it.
#
# Usage (Azure Cloud Shell or local Bash with Azure CLI logged in):
#   chmod +x infra/azure/deploy-ollama.sh
#   ./infra/azure/deploy-ollama.sh
#
# Optional overrides:
#   RESOURCE_GROUP=rg-tutormatch
#   APP_NAME=tutormatch-app
#   OLLAMA_APP_NAME=tutormatch-ollama
#   OLLAMA_IMAGE=ghcr.io/emitirnovan/tutormatch-ollama:latest
#   OLLAMA_CPU=4.0
#   OLLAMA_MEMORY=8.0Gi
#   OLLAMA_MIN_REPLICAS=1          # Set 0 to scale-to-zero when idle (cost control)
#   WORKLOAD_PROFILE=""            # Optional: e.g. Consumption-GPU-NC8as-T4
# =============================================================================
set -euo pipefail

RESOURCE_GROUP="${RESOURCE_GROUP:-rg-tutormatch}"
APP_NAME="${APP_NAME:-tutormatch-app}"
OLLAMA_APP_NAME="${OLLAMA_APP_NAME:-tutormatch-ollama}"
OLLAMA_IMAGE="${OLLAMA_IMAGE:-ghcr.io/emitirnovan/tutormatch-ollama:latest}"
OLLAMA_CPU="${OLLAMA_CPU:-4.0}"
OLLAMA_MEMORY="${OLLAMA_MEMORY:-8.0Gi}"
OLLAMA_MIN_REPLICAS="${OLLAMA_MIN_REPLICAS:-1}"
OLLAMA_MAX_REPLICAS="${OLLAMA_MAX_REPLICAS:-1}"
WORKLOAD_PROFILE="${WORKLOAD_PROFILE:-}"
FILE_SHARE_NAME="${FILE_SHARE_NAME:-ollama-models}"
STORAGE_MOUNT_NAME="${STORAGE_MOUNT_NAME:-ollama-storage}"

echo "=== [1/6] Discovering Azure Container Apps Environment from ${APP_NAME} ==="
APP_JSON=$(az containerapp show --name "$APP_NAME" --resource-group "$RESOURCE_GROUP" -o json)
LOCATION=$(echo "$APP_JSON" | python3 -c "import sys, json; print(json.load(sys.stdin)['location'])")
ENV_ID=$(echo "$APP_JSON" | python3 -c "import sys, json; print(json.load(sys.stdin)['properties']['managedEnvironmentId'])")
ENV_NAME="${ENV_ID##*/}"
APP_FQDN=$(echo "$APP_JSON" | python3 -c "import sys, json; print(json.load(sys.stdin)['properties']['configuration']['ingress']['fqdn'])")

echo "  Resource Group : $RESOURCE_GROUP"
echo "  Location       : $LOCATION"
echo "  ACA Environment: $ENV_NAME"
echo "  App Live URL   : https://$APP_FQDN"

echo "=== [2/6] Ensuring Azure Storage Account & Azure Files Share (${FILE_SHARE_NAME}) ==="
STORAGE_ACCOUNT="${STORAGE_ACCOUNT:-}"
if [ -z "$STORAGE_ACCOUNT" ]; then
    EXISTING_SA=$(az storage account list --resource-group "$RESOURCE_GROUP" --query "[?starts_with(name, 'sttutormatchai')].name | [0]" -o tsv || true)
    if [ -n "$EXISTING_SA" ]; then
        STORAGE_ACCOUNT="$EXISTING_SA"
    else
        SUFFIX=$(echo -n "${RESOURCE_GROUP}${ENV_NAME}" | sha256sum | cut -c1-8)
        STORAGE_ACCOUNT="sttutormatchai${SUFFIX}"
    fi
fi

if ! az storage account show --name "$STORAGE_ACCOUNT" --resource-group "$RESOURCE_GROUP" >/dev/null 2>&1; then
    echo "  Creating storage account ${STORAGE_ACCOUNT} in ${LOCATION}..."
    az storage account create \
        --name "$STORAGE_ACCOUNT" \
        --resource-group "$RESOURCE_GROUP" \
        --location "$LOCATION" \
        --sku Standard_LRS \
        --kind StorageV2 \
        --allow-blob-public-access false \
        --min-tls-version TLS1_2 \
        -o none
else
    echo "  Reusing existing storage account ${STORAGE_ACCOUNT}."
fi

STORAGE_KEY=$(az storage account keys list \
    --resource-group "$RESOURCE_GROUP" \
    --account-name "$STORAGE_ACCOUNT" \
    --query "[0].value" -o tsv)

az storage share-rm create \
    --resource-group "$RESOURCE_GROUP" \
    --storage-account "$STORAGE_ACCOUNT" \
    --name "$FILE_SHARE_NAME" \
    --quota 30 \
    -o none

echo "=== [3/6] Registering persistent storage '${STORAGE_MOUNT_NAME}' on ACA Environment '${ENV_NAME}' ==="
az containerapp env storage set \
    --name "$ENV_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --storage-name "$STORAGE_MOUNT_NAME" \
    --azure-file-account-name "$STORAGE_ACCOUNT" \
    --azure-file-account-key "$STORAGE_KEY" \
    --azure-file-share-name "$FILE_SHARE_NAME" \
    --access-mode ReadWrite \
    -o none

echo "=== [4/6] Deploying internal-only Container App '${OLLAMA_APP_NAME}' ==="
WORKLOAD_PROFILE_YAML=""
if [ -n "$WORKLOAD_PROFILE" ]; then
    WORKLOAD_PROFILE_YAML="  workloadProfileName: ${WORKLOAD_PROFILE}"
fi

TMP_YAML=$(mktemp)
trap 'rm -f "$TMP_YAML"' EXIT

cat > "$TMP_YAML" <<EOF
type: Microsoft.App/containerApps
location: ${LOCATION}
properties:
  managedEnvironmentId: ${ENV_ID}
${WORKLOAD_PROFILE_YAML}
  configuration:
    activeRevisionsMode: Single
    ingress:
      external: false
      targetPort: 11434
      transport: http
      allowInsecure: true
  template:
    containers:
      - name: ollama
        image: ${OLLAMA_IMAGE}
        resources:
          cpu: ${OLLAMA_CPU}
          memory: ${OLLAMA_MEMORY}
        env:
          - name: OLLAMA_HOST
            value: 0.0.0.0:11434
          - name: OLLAMA_MODELS
            value: /root/.ollama/models
          - name: OLLAMA_KEEP_ALIVE
            value: 30m
          - name: OLLAMA_MAX_LOADED_MODELS
            value: "2"
          - name: OLLAMA_NUM_PARALLEL
            value: "2"
          - name: OLLAMA_PRELOAD_MODELS
            value: "bge-m3 qwen3:4b-instruct"
        volumeMounts:
          - volumeName: ollama-models-vol
            mountPath: /root/.ollama
        probes:
          - type: Startup
            httpGet:
              path: /
              port: 11434
            initialDelaySeconds: 5
            periodSeconds: 10
            failureThreshold: 30
          - type: Liveness
            httpGet:
              path: /
              port: 11434
            initialDelaySeconds: 30
            periodSeconds: 30
            failureThreshold: 5
    scale:
      minReplicas: ${OLLAMA_MIN_REPLICAS}
      maxReplicas: ${OLLAMA_MAX_REPLICAS}
      rules:
        - name: http-rule
          http:
            metadata:
              concurrentRequests: "10"
    volumes:
      - name: ollama-models-vol
        storageType: AzureFile
        storageName: ${STORAGE_MOUNT_NAME}
EOF

if az containerapp show --name "$OLLAMA_APP_NAME" --resource-group "$RESOURCE_GROUP" >/dev/null 2>&1; then
    echo "  Updating existing Container App '${OLLAMA_APP_NAME}'..."
    az containerapp update \
        --name "$OLLAMA_APP_NAME" \
        --resource-group "$RESOURCE_GROUP" \
        --yaml "$TMP_YAML" \
        -o none
else
    echo "  Creating new Container App '${OLLAMA_APP_NAME}'..."
    az containerapp create \
        --name "$OLLAMA_APP_NAME" \
        --resource-group "$RESOURCE_GROUP" \
        --yaml "$TMP_YAML" \
        -o none
fi

OLLAMA_INTERNAL_FQDN=$(az containerapp show \
    --name "$OLLAMA_APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --query "properties.configuration.ingress.fqdn" -o tsv)

echo "  Internal Ollama FQDN: http://${OLLAMA_INTERNAL_FQDN}"

echo "=== [5/6] Wiring '${APP_NAME}' environment variables to '${OLLAMA_APP_NAME}' ==="
az containerapp update \
    --name "$APP_NAME" \
    --resource-group "$RESOURCE_GROUP" \
    --set-env-vars \
        "Ollama__BaseUrl=http://${OLLAMA_INTERNAL_FQDN}" \
        "Ollama__Model=bge-m3" \
        "Ollama__TimeoutSeconds=60" \
        "Ollama__QueryTimeoutMilliseconds=8000" \
        "Ollama__BackfillMissingEmbeddingsOnStartup=true" \
        "TutorChat__BaseUrl=http://${OLLAMA_INTERNAL_FQDN}/v1" \
        "TutorChat__Model=qwen3:4b-instruct" \
        "TutorChat__TimeoutSeconds=120" \
    -o none

echo "=== [6/6] Deployment complete! ==="
echo ""
echo "Verify AI readiness & model preload status (first pull of ~4 GB takes 2-5 min):"
echo "  curl https://${APP_FQDN}/health/ai"
echo ""
echo "Follow model download progress:"
echo "  az containerapp logs show --name ${OLLAMA_APP_NAME} --resource-group ${RESOURCE_GROUP} --follow"
