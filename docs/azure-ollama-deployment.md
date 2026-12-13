# Azure Container Apps — Deploy AI Ollama (`bge-m3` & `qwen3:4b-instruct`)

Acest ghid descrie arhitectura, securizarea, deployment-ul și controlul costurilor pentru rularea modelelor AI **Ollama** (`bge-m3` pentru căutare semantică și `qwen3:4b-instruct` pentru asistentul de chat) pe **Azure Container Apps** (Issue #79).

---

## 1. Arhitectură Cloud (Compatibilă cu Azure Container Apps Express — `austriaeast`)

```mermaid
flowchart LR
    User["Browser (Student / Tutor)"] -->|"HTTPS (443)"| App["tutormatch-app\n(.NET 11 + Angular SPA)"]
    App -->|"TDS TLS (1433)"| Sql[("Azure SQL\n(EF Core Migrations)")]
    App -->|"HTTPS + Bearer Secret\n/api/embed"| Embed["tutormatch-ollama-embed\n(nginx Auth Proxy -> Ollama bge-m3)\n4 vCPU / 8 GiB RAM"]
    App -->|"HTTPS + Bearer Secret\n/v1/chat/completions"| Chat["tutormatch-ollama\n(nginx Auth Proxy -> Ollama qwen3:4b-instruct)\n4 vCPU / 8 GiB RAM"]
```

### Decizii cheie de Cloud Engineering
- **Separare pe două containere dedicate (`tutormatch-ollama` + `tutormatch-ollama-embed`):** pe Azure Container Apps în `austriaeast` (Express Environment), fiecare container de `4.0 CPU / 8.0Gi RAM` dispune de `8 GiB` disc efemer (~3.2 GB liberi după imaginea de bază). Separarea pe două containere oferă headroom confortabil (`bge-m3` = 1.2 GB, `qwen3:4b-instruct` = 2.5 GB) și izolare completă: chat-ul AI nu blochează niciodată căutarea semantică.
- **Securizare cu Bearer API Key (`nginx-light` auth guard):** `infra/ollama/Dockerfile` include un proxy `nginx` care leagă Ollama strict pe `127.0.0.1:11435` și respinge cu **`401 Unauthorized`** orice apel fără antetul `Authorization: Bearer <ollama-api-key>`. Cheia random pe 256 de biți este stocată exclusiv ca **Azure Container Apps Secret** (`ollama-api-key`) și transmisă prin HTTPS către `tutormatch-app`.
- **Descărcare ultra-rapidă + backfill rezilient:** în datacenter-ul Azure, modelele se descarcă la ~350–415 MB/s (6s pentru `bge-m3`, 13s pentru `qwen3:4b-instruct`), iar `EmbeddingBackfillBackgroundService` populează secvențial cu retry vectorii din baza de date.

---

## 2. Deployment în 1 comandă (Azure Cloud Shell)

După merge-ul pe `main` (care publică automat `ghcr.io/emitirnovan/tutormatch-ollama:latest` și imaginea nouă `tutormatch:sha-...`):

```bash
cd ~/TutorMatch && git pull && chmod +x infra/azure/deploy-ollama.sh && ./infra/azure/deploy-ollama.sh
```

Scriptul face automat:
1. Generează o cheie random `ollama-api-key` (64 caractere hex) și o stochează ca **Secret** pe containere.
2. Creează/actualizează **`tutormatch-ollama`** (`qwen3:4b-instruct`) și **`tutormatch-ollama-embed`** (`bge-m3`).
3. Conectează **`tutormatch-app`** prin HTTPS + `secretref:ollama-api-key` la ambele containere.

---

## 3. Verificare end-to-end

1. **Verifică securitatea (trebuie să primești `HTTP/2 401`):**
   ```bash
   curl -i https://<fqdn-tutormatch-ollama-embed>/api/tags | head -n 1
   ```
2. **Verifică starea ambelor modele + embeddings în browser:**
   ```text
   https://<fqdn-tutormatch-app>/health/ai
   ```
   Răspuns așteptat:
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
   - Căutare semantică: *„am nevoie de ajutor cu pointerii și arborii binari”* → **`mode: semantic`**.
   - AI Chat widget: *„Caut un tutore bun pentru C# sau SQL sub 90 lei”* → răspuns în română cu carduri de tutori.

---

## 4. Controlul costurilor (Azure for Students)

- **Oprire / scale-to-zero când nu prezinți (~$0/oră):**
  ```bash
  az containerapp update --name tutormatch-ollama --resource-group rg-tutormatch --min-replicas 0 --max-replicas 1
  az containerapp update --name tutormatch-ollama-embed --resource-group rg-tutormatch --min-replicas 0 --max-replicas 1
  ```
- **Pornire caldă cu 2 minute înainte de demo/prezentare:** rulează comanda de mai sus cu `--min-replicas 1`.
