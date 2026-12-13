<#
.SYNOPSIS
    Provisionează containerul AI Ollama (bge-m3 & qwen3:4b-instruct) pe Azure Container Apps
    cu ingress intern și volum persistent Azure Files, apoi conectează tutormatch-app la el.
.EXAMPLE
    .\infra\azure\deploy-ollama.ps1
.EXAMPLE
    # Pentru cost minim când nu prezinți (scale-to-zero):
    .\infra\azure\deploy-ollama.ps1 -MinReplicas 0
.EXAMPLE
    # Cu profil GPU (dacă subscripția Azure are cotă GPU):
    .\infra\azure\deploy-ollama.ps1 -WorkloadProfile "Consumption-GPU-NC8as-T4" -Cpu "4.0" -Memory "16.0Gi"
#>

[CmdletBinding()]
param(
    [string]$ResourceGroup = "rg-tutormatch",
    [string]$AppName = "tutormatch-app",
    [string]$OllamaAppName = "tutormatch-ollama",
    [string]$OllamaImage = "ghcr.io/emitirnovan/tutormatch-ollama:latest",
    [string]$Cpu = "4.0",
    [string]$Memory = "8.0Gi",
    [int]$MinReplicas = 1,
    [int]$MaxReplicas = 1,
    [string]$WorkloadProfile = "",
    [string]$StorageAccount = "",
    [string]$FileShareName = "ollama-models",
    [string]$StorageMountName = "ollama-storage"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Write-Host "`n=== [1/6] Descoperire Azure Container Apps Environment din '$AppName' ===" -ForegroundColor Cyan
$appInfo = az containerapp show --name $AppName --resource-group $ResourceGroup -o json | ConvertFrom-Json
$location = $appInfo.location
$envId = $appInfo.properties.managedEnvironmentId
$envName = ($envId -split "/")[-1]
$appFqdn = $appInfo.properties.configuration.ingress.fqdn

Write-Host "  Resource Group : $ResourceGroup"
Write-Host "  Location       : $location"
Write-Host "  ACA Environment: $envName"
Write-Host "  App Live URL   : https://$appFqdn"

Write-Host "`n=== [2/6] Configurare Azure Storage Account & File Share '$FileShareName' ===" -ForegroundColor Cyan
if ([string]::IsNullOrWhiteSpace($StorageAccount)) {
    $existingSa = az storage account list --resource-group $ResourceGroup --query "[?starts_with(name, 'sttutormatchai')].name | [0]" -o tsv
    if (-not [string]::IsNullOrWhiteSpace($existingSa)) {
        $StorageAccount = $existingSa.Trim()
    }
    else {
        $sha = [System.Security.Cryptography.SHA256]::Create()
        $hashBytes = $sha.ComputeHash([System.Text.Encoding]::UTF8.GetBytes("$ResourceGroup$envName"))
        $suffix = ([BitConverter]::ToString($hashBytes).Replace("-", "").ToLowerInvariant()).Substring(0, 8)
        $StorageAccount = "sttutormatchai$suffix"
    }
}

$saExists = $false
try {
    az storage account show --name $StorageAccount --resource-group $ResourceGroup -o none 2>$null
    if ($LASTEXITCODE -eq 0) { $saExists = $true }
}
catch { }

if (-not $saExists) {
    Write-Host "  Creare storage account '$StorageAccount' în '$location'..." -ForegroundColor Yellow
    az storage account create `
        --name $StorageAccount `
        --resource-group $ResourceGroup `
        --location $location `
        --sku Standard_LRS `
        --kind StorageV2 `
        --allow-blob-public-access false `
        --min-tls-version TLS1_2 `
        -o none
}
else {
    Write-Host "  Refolosire storage account existent '$StorageAccount'."
}

$storageKey = (az storage account keys list --resource-group $ResourceGroup --account-name $StorageAccount --query "[0].value" -o tsv).Trim()

az storage share-rm create `
    --resource-group $ResourceGroup `
    --storage-account $StorageAccount `
    --name $FileShareName `
    --quota 30 `
    -o none

Write-Host "`n=== [3/6] Montare storage '$StorageMountName' pe ACA Environment '$envName' ===" -ForegroundColor Cyan
az containerapp env storage set `
    --name $envName `
    --resource-group $ResourceGroup `
    --storage-name $StorageMountName `
    --azure-file-account-name $StorageAccount `
    --azure-file-account-key $storageKey `
    --azure-file-share-name $FileShareName `
    --access-mode ReadWrite `
    -o none

Write-Host "`n=== [4/6] Deploy Container App intern '$OllamaAppName' ===" -ForegroundColor Cyan
$workloadProfileLine = if ([string]::IsNullOrWhiteSpace($WorkloadProfile)) { "" } else { "  workloadProfileName: $WorkloadProfile" }

$yamlContent = @"
type: Microsoft.App/containerApps
location: $location
properties:
  managedEnvironmentId: $envId
$workloadProfileLine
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
        image: $OllamaImage
        resources:
          cpu: $Cpu
          memory: $Memory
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
      minReplicas: $MinReplicas
      maxReplicas: $MaxReplicas
      rules:
        - name: http-rule
          http:
            metadata:
              concurrentRequests: "10"
    volumes:
      - name: ollama-models-vol
        storageType: AzureFile
        storageName: $StorageMountName
"@

$tmpYaml = [System.IO.Path]::GetTempFileName() + ".yaml"
[System.IO.File]::WriteAllText($tmpYaml, $yamlContent, [System.Text.Encoding]::UTF8)

try {
    $ollamaExists = $false
    try {
        az containerapp show --name $OllamaAppName --resource-group $ResourceGroup -o none 2>$null
        if ($LASTEXITCODE -eq 0) { $ollamaExists = $true }
    }
    catch { }

    if ($ollamaExists) {
        Write-Host "  Actualizare Container App existent '$OllamaAppName'..."
        az containerapp update --name $OllamaAppName --resource-group $ResourceGroup --yaml $tmpYaml -o none
    }
    else {
        Write-Host "  Creare Container App nou '$OllamaAppName'..."
        az containerapp create --name $OllamaAppName --resource-group $ResourceGroup --yaml $tmpYaml -o none
    }
}
finally {
    Remove-Item -Path $tmpYaml -Force -ErrorAction SilentlyContinue
}

$ollamaInternalFqdn = (az containerapp show --name $OllamaAppName --resource-group $ResourceGroup --query "properties.configuration.ingress.fqdn" -o tsv).Trim()
Write-Host "  FQDN intern Ollama: http://$ollamaInternalFqdn" -ForegroundColor Green

Write-Host "`n=== [5/6] Conectare '$AppName' la '$OllamaAppName' ===" -ForegroundColor Cyan
az containerapp update `
    --name $AppName `
    --resource-group $ResourceGroup `
    --set-env-vars `
        "Ollama__BaseUrl=http://$ollamaInternalFqdn" `
        "Ollama__Model=bge-m3" `
        "Ollama__TimeoutSeconds=60" `
        "Ollama__QueryTimeoutMilliseconds=8000" `
        "Ollama__BackfillMissingEmbeddingsOnStartup=true" `
        "TutorChat__BaseUrl=http://$ollamaInternalFqdn/v1" `
        "TutorChat__Model=qwen3:4b-instruct" `
        "TutorChat__TimeoutSeconds=120" `
    -o none

Write-Host "`n=== [6/6] Finalizat cu succes! ===" -ForegroundColor Green
Write-Host "Verifică starea modelelor & embeddings (primul download ~4 GB durează 2-5 min):" -ForegroundColor Cyan
Write-Host "  https://$appFqdn/health/ai"
Write-Host "`nUrmărește descărcarea modelelor în log-uri:" -ForegroundColor Cyan
Write-Host "  az containerapp logs show --name $OllamaAppName --resource-group $ResourceGroup --follow"
