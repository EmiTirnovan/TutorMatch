# Azure Container Apps — Deploy AI Ollama (`bge-m3` & `qwen3:4b-instruct`)

Acest ghid descrie arhitectura, deployment-ul, operarea și controlul costurilor pentru rularea modelelor AI **Ollama** (`bge-m3` pentru căutare semantică și `qwen3:4b-instruct` pentru asistentul de chat) pe **Azure Container Apps** (Issue #79).

---

## 1. Arhitectură Cloud

```mermaid
flowchart LR
    User["Browser (Student / Tutor)"] -->|"HTTPS (443)"| App["tutormatch-app\n(.NET 11 + Angular SPA)\nExternal Ingress"]
    App -->|"TDS TLS (1433)"| Sql[("Azure SQL\n(EF Core Migrations)")]
    App -->|"Internal HTTP (80 -> 11434)\n/api/embed & /v1/chat/completions"| Ollama["tutormatch-ollama\n(Ollama: bge-m3 + qwen3:4b-instruct)\nInternal Ingress ONLY"]
    Ollama -->|"SMB Mount\n/root/.ollama"| Files[("Azure Files Share\nollama-models (30 GiB)")]
```

### Decizii cheie de Cloud Engineering
- **Securitate rețea:** `tutormatch-ollama` folosește **`ingress: internal`** (neexpus pe internet); doar containerele din același Azure Container Apps Environment (`tutormatch-app`) îl pot apela.
- **Persistență modele:** Azure Files Share (`ollama-models`) montat la `/root/.ollama` păstrează cele ~4 GB de weights (`bge-m3` ~1.2 GB + `qwen3:4b-instruct` ~2.6 GB) între restart-uri și revizii noi fără re-download.
- **Zero thrashing în RAM:** `OLLAMA_MAX_LOADED_MODELS=2` + `OLLAMA_KEEP_ALIVE=30m` + `8.0Gi` RAM permit păstrarea simultană în memorie a ambelor modele (chat-ul apelează tool-ul `search_tutors` care folosește `bge-m3` în mijlocul unei conversații `qwen3`).
- **Backfill rezilient de embeddings:** `EmbeddingBackfillBackgroundService` populează secvențial vectorii pentru tutorii existenți cu retry + backoff la pornirea din cloud, evitând suprasolicitarea CPU la cold-start.

---

## 2. Provisioning inițial (o singură dată)

### Pasul 1 — Asigură-te că imaginea `tutormatch-ollama` e publică în GHCR
După merge-ul PR-ului pe `main`, workflow-ul `.github/workflows/deploy-ollama.yml` construiește și publică automat:
```text
ghcr.io/emitirnovan/tutormatch-ollama:latest
```
Verifică în **GitHub → Profile/Repo → Packages → `tutormatch-ollama` → Package settings → Change visibility → Public** (la fel ca imaginea `tutormatch`), ca Azure Container Apps să o poată descărca fără credențiale suplimentare.

### Pasul 2 — Rulează scriptul de provisioning (Azure Cloud Shell sau PowerShell)

**Varianta A — Azure Cloud Shell (Bash, cel mai simplu — nu necesită instalare locală):**
```bash
git clone https://github.com/EmiTirnovan/TutorMatch.git && cd TutorMatch
chmod +x infra/azure/deploy-ollama.sh
./infra/azure/deploy-ollama.sh
```

**Varianta B — Windows PowerShell (cu Azure CLI instalat și `az login` făcut):**
```powershell
.\infra\azure\deploy-ollama.ps1
```

Scriptul face automat și idempotent:
1. Descoperă regiunea (`austriaeast`) și ACA Environment-ul din `tutormatch-app`.
2. Creează un Azure Storage Account (`sttutormatchai...`) + File Share `ollama-models` (30 GiB).
3. Montează File Share-ul în ACA Environment (`ollama-storage`).
4. Creează Container App-ul intern `tutormatch-ollama` (`4.0 CPU`, `8.0Gi RAM`, probes pe `/`, mount la `/root/.ollama`).
5. Configurează variabilele de mediu pe `tutormatch-app`:
   - `Ollama__BaseUrl=http://<fqdn-intern-ollama>`
   - `Ollama__Model=bge-m3`
   - `Ollama__TimeoutSeconds=60`
   - `Ollama__QueryTimeoutMilliseconds=8000`
   - `Ollama__BackfillMissingEmbeddingsOnStartup=true`
   - `TutorChat__BaseUrl=http://<fqdn-intern-ollama>/v1`
   - `TutorChat__Model=qwen3:4b-instruct`
   - `TutorChat__TimeoutSeconds=120`

---

## 3. Verificare end-to-end după deploy

1. **Urmărește prima descărcare a modelelor** (~2–5 minute o singură dată, apoi sunt salvate în Azure Files):
   ```bash
   az containerapp logs show --name tutormatch-ollama --resource-group rg-tutormatch --follow
   ```
   Vei vedea: `Model preload pass complete.`
2. **Verifică endpoint-ul de diagnostic AI** în browser:
   ```text
   https://<fqdn-tutormatch-app>/health/ai
   ```
   Răspuns așteptat când totul este gata:
   ```json
   {
     "status": "ready",
     "ollamaReachable": true,
     "embeddingModel": { "name": "bge-m3", "ready": true },
     "chatModel": { "name": "qwen3:4b-instruct", "ready": true },
     "embeddings": { "tutorsWithEmbeddings": 6, "tutorsTotal": 6 }
   }
   ```
3. **Testează live pe site:**
   - În bara de căutare de pe site, caută *„am nevoie de ajutor cu pointerii și arborii binari”* → trebuie să apară badge-ul **Semantic AI** (`mode: "semantic"`), fără fallback.
   - Deschide widget-ul de **AI Chat** și întreabă *„Vreau un tutore bun pentru C# sau SQL sub 90 lei”* → trebuie să răspundă în română cu carduri reale de tutori.

---

## 4. Controlul costurilor (Azure for Students) & Opțiunea GPU

### Control costuri pe Consumption CPU (`4 vCPU / 8 GiB`)
- **În afara prezentărilor / demo-ului (cost aproape $0 când nu e folosit):** setează `minReplicas = 0` (scale-to-zero; modelele rămân pe Azure Files și costă ~\$0.20/lună):
  ```bash
  az containerapp update --name tutormatch-ollama --resource-group rg-tutormatch --min-replicas 0 --max-replicas 1
  ```
- **Cu 5 minute înainte de prezentare / evaluare (răspuns instant fără cold-start):** setează `minReplicas = 1`:
  ```bash
  az containerapp update --name tutormatch-ollama --resource-group rg-tutormatch --min-replicas 1 --max-replicas 1
  ```

### Opțiune GPU (dacă subscripția are cotă de GPU Workload Profile)
Dacă ai activat un profil GPU în Azure Container Apps Environment (ex. `Consumption-GPU-NC8as-T4`), poți rula direct:
```bash
WORKLOAD_PROFILE=Consumption-GPU-NC8as-T4 OLLAMA_CPU=4.0 OLLAMA_MEMORY=16.0Gi ./infra/azure/deploy-ollama.sh
```
*(Atenție: profilul GPU consumă rapid creditul Azure for Students dacă `minReplicas=1` — folosește `minReplicas=0` în afara prezentărilor!)*

---

## 5. Rulare locală cu Docker Compose (oglindă a topologiei Azure)

```bash
docker compose -f docker-compose.ai.yml up --build
```
Aplicația pornește pe `http://localhost:8080`, conectată la containerul `tutormatch-ollama` din rețeaua internă Docker.
