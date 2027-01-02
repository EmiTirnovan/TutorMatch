# TutorMatch – Descriere proiect și împărțirea pe module

## Rulare rapidă și testare

### Testare manuală (Postman)

1. Pornește aplicația din rădăcina repository-ului rulând comanda: `dotnet run --project TutorMatch/src/TutorMatch.Api` (API-ul pornește pe `http://localhost:5245`).
2. Deschide Postman și importă colecția din `/postman/TutorMatch.postman_collection.json` folosind butonul **Import**.
3. Rulează cererile direct din **Run collection** sau individual (variabila `{{baseUrl}}` este deja preconfigurată la `http://localhost:5245`).

### Cont de administrator inițial

Rolul `Admin` nu se poate obține prin `POST /api/auth/register` (răspunde `400 Auth.InvalidRole`). Contul inițial se creează automat la pornirea API-ului, din configurare. Nu există parole în repository.

| Cheie | Descriere |
|---|---|
| `AdminSeed:Email` | Emailul adminului |
| `AdminSeed:Password` | Parola (minim 12 caractere) |
| `AdminSeed:FullName` | Numele afișat |

**Local (recomandat):** fiecare dezvoltator își setează propriile valori cu user-secrets, care nu intră în git:

```bash
dotnet user-secrets set "AdminSeed:Email" "admin@tutormatch.local" --project TutorMatch/src/TutorMatch.Api
dotnet user-secrets set "AdminSeed:Password" "<parola-de-minim-12-caractere>" --project TutorMatch/src/TutorMatch.Api
dotnet user-secrets set "AdminSeed:FullName" "Platform Admin" --project TutorMatch/src/TutorMatch.Api
```

Alternativ, cu variabile de mediu: `AdminSeed__Email`, `AdminSeed__Password`, `AdminSeed__FullName`. În Azure se setează în *Application settings* (sau Key Vault).

Reguli: seeding-ul este idempotent (un cont existent nu se modifică niciodată, nici parola, nici rolul); dacă lipsește o valoare sau parola e prea scurtă, seeding-ul este sărit cu un avertisment în log, iar aplicația pornește normal; parola nu apare în log-uri. Logarea se face pe ecranul obișnuit de login. Dacă pierzi parola, șterge userul din baza de date și repornește aplicația.

### Comenzi CLI pentru Build, Testare și Raport de Acoperire (DoD)

Toate comenzile de mai jos se execută din rădăcina repository-ului:

a. **Restaurare dependințe și build:**
```bash
dotnet build TutorMatch/TutorMatch.sln
```

b. **Rulare teste unitare (fără cele de integrare):**
```bash
dotnet test TutorMatch/TutorMatch.sln --filter "Category!=Integration"
```

c. **Rulare teste de integrare:**
```bash
dotnet test TutorMatch/TutorMatch.sln --filter "Category=Integration"
```

d. **Generare raport de acoperire a codului cu Coverlet:**
```bash
dotnet test TutorMatch/TutorMatch.sln --collect:"XPlat Code Coverage" --results-directory ./coverage
```

e. **Generare și vizualizare raport HTML cu ReportGenerator:**
```bash
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"coverage/**/coverage.cobertura.xml" -targetdir:"coveragereport" -reporttypes:"Html;TextSummary"
```
*Cale de vizualizare raport:* Deschide fișierul `coveragereport/index.html` în orice browser web. Folderele `coverage/`, `coveragereport/` și `TestResults/` sunt generate local și ignorate de git.

f. **Coverage frontend (Vitest):**
```bash
cd frontend && npx ng test --watch=false --coverage
```
Raportul se generează în `frontend/coverage/`.

**Coverage în CI:** workflow-ul `.github/workflows/ci.yml` rulează testele backend cu Coverlet la fiecare PR, generează raportul cu ReportGenerator, îl afișează în sumarul job-ului (`$GITHUB_STEP_SUMMARY`) și îl publică ca artefact (`backend-coverage-report`). Build-ul pică dacă acoperirea pe linii scade sub **80%** (valoarea curentă raportată de ReportGenerator este ~84%; pragul se schimbă din variabila `MIN_LINE_COVERAGE`). Job-ul frontend publică raportul Vitest ca artefact `frontend-coverage-report`, fără prag.

**Migrări Azure SQL (producție):** migrațiile SQL Server sunt separate în `TutorMatch/src/TutorMatch.Api/Infrastructure/Persistence/SqlServerMigrations/` (`SqlServerTutorMatchDbContext`). Vezi ghidul complet pentru migrări, tranziție Azure SQL și configurare Azure Container Apps în [docs/azure-sql-migrations.md](docs/azure-sql-migrations.md).

**Deploy AI Ollama pe Azure (`bge-m3` & `qwen3:4b-instruct`):** vezi containerul dedicat (`infra/ollama/Dockerfile`), scripturile de provisioning Azure CLI (`infra/azure/deploy-ollama.sh` / `.ps1`) și ghidul de operare & cost control în [docs/azure-ollama-deployment.md](docs/azure-ollama-deployment.md).

**Echipa:** Emi, Razvan, Cosmin, Valentin, Andrei  
**Stadiu document:** împărțirea pe module (sprint-urile se stabilesc ulterior)

---

## 1. Despre proiect

**TutorMatch** este o platformă de tutoriat între colegi: un student din anul 3 ajută un student din anul 1 la algoritmi. Diferența față de o listă clasică de materii este că studentul își scrie problema în text liber (ex. *„am nevoie de ajutor cu pointerii”*), iar un modul AI (embeddings prin Ollama) găsește tutorele potrivit.

### Funcționalități

**Tutori**
- Înregistrare tutor: bio, materii, tarif orar, disponibilitate.
- Actualizare disponibilitate (listă de intervale `DateRange`).
- Vizualizare profil tutor, cu recenziile primite (notă medie, distribuție pe stele, lista recenziilor).

**Căutare**
- Căutare clasică cu filtre (materie, preț, rating minim, disponibilitate), paginare și sortare (după preț sau după cel mai mare rating).
- Căutare semantică: `GET /api/tutors/semantic-search?q=...` întoarce top 5 tutori după similaritate cosinus.
- Fallback automat pe căutarea clasică dacă Ollama nu răspunde, cu `mode: "keyword"` în răspuns.

**Sesiuni**
- Rezervare sesiune pe un interval.
- Anulare sesiune (gratuit cu cel puțin 12h înainte, altfel `LateCancelled`).
- Marcare sesiune ca finalizată.
- Listarea sesiunilor proprii, cu rating-ul acordat pentru cele evaluate.

**Rating**
- Se poate acorda doar după o sesiune `Completed`, o singură dată per sesiune.
- Rating-ul acordat se vede pe cardul sesiunii (stele, notă, comentariu), iar butonul de evaluare dispare.
- Nota medie, numărul de recenzii și distribuția pe stele apar pe profilul tutorelui.

### Reguli de domeniu (invariante)
| # | Regulă |
|---|--------|
| R1 | Sesiunile aceluiași tutore nu se suprapun niciodată (`DateRange.Overlaps`). |
| R2 | Două rezervări simultane pe același slot se rezolvă cu `Version` (optimistic concurrency) și răspuns **409**. |
| R3 | Anulare gratuită cu ≥ 12h înainte de start; mai târziu → `LateCancelled`. |
| R4 | Un student are maxim 2 sesiuni pe zi. |
| R5 | Rating doar după `Completed`, o singură dată per sesiune. |

### Cele 9 slice-uri + modulul AI
`RegisterTutor`, `UpdateAvailability`, `SearchTutors`, `GetTutorById`, `BookSession`, `CancelSession`, `CompleteSession`, `RateSession`, `GetMySessions` + **SemanticSearch** (Ollama).

---

## 2. Principiu de împărțire

Fiecare membru deține un **modul vertical end-to-end**: backend (slice-uri + domeniu + persistență), frontend (pagini/componente), teste (unit, integrare, UI/E2E unde are sens) și documentație scurtă. Astfel toți exersăm tot lanțul, nu doar un strat.

Modulele au dificultate echilibrată și fiecare conține câte un subiect „greu” din care învățăm ceva diferit: modelare de domeniu, concurență, reguli de timp, căutare, AI.

---

## 3. Modulele

### 👤 Emi – Modulul **Tutori & Disponibilitate** (fundația domeniului)

**Slice-uri:** `RegisterTutor`, `UpdateAvailability`, `GetTutorById`

**Backend**
- Agregatul `Tutor` (bio, materii, tarif orar, disponibilitate).
- Value object-ul **`DateRange`** cu `Overlaps`, `Contains`, validări (start < end) – folosit de toată echipa.
- Validarea disponibilității (fără intervale suprapuse în aceeași listă).
- Persistență SQLite pentru tutori și disponibilitate.
- Publicarea unui eveniment/notificare „TutorSaved” (la înregistrare și la update de profil), pe care îl consumă modulul AI.

**Frontend**
- Formular de înregistrare tutor.
- Editor de disponibilitate (adăugare/ștergere intervale).
- Pagina de profil tutor.

**Teste**
- Unit tests foarte solide pe `DateRange` (suprapuneri, margini, intervale adiacente).
- Teste de validare pentru Tutor.
- Teste de integrare pe endpoint-urile celor 3 slice-uri.

**Ce învață:** modelare de domeniu (DDD), value objects, validări, publicare de evenimente.

> ⚠️ **Dependență critică:** `DateRange` și agregatul `Tutor` trebuie livrate **primele**, pentru că Razvan și Cosmin se bazează pe ele. Emi publică o versiune minimă în primele zile.

---

### 📅 Razvan – Modulul **Rezervări & Concurență**

**Slice-uri:** `BookSession`

**Backend**
- Agregatul `Session` (tutor, student, interval, status, `Version`).
- Regula R1: fără suprapuneri pe același tutore.
- Regula R2: **optimistic concurrency** cu `Version`, răspuns **409** la conflict.
- Regula R4: maxim 2 sesiuni pe zi per student.
- Verificarea că intervalul cerut se încadrează în disponibilitatea tutorelui.
- Persistență SQLite pentru sesiuni, inclusiv coloana de versiune.

**Frontend**
- Selector de slot / calendar pe profilul tutorelui.
- Fluxul de rezervare + tratarea clară a erorilor (409 „slot ocupat”, limită zilnică atinsă).

**Teste**
- Unit tests pe regulile R1 și R4.
- **Test de concurență:** două rezervări în paralel pe același slot → una reușește, una primește 409.
- Teste de integrare end-to-end pe `BookSession`.

**Ce învață:** concurență, optimistic locking, invariante de domeniu, teste cu task-uri paralele.

**Flux de rezervare (Angular):** `SlotPickerComponent` afișează pe profilul tutorelui sloturi de 60 de minute din disponibilitate, fără cele deja rezervate. `BookSessionModalComponent` trimite `POST /api/sessions`:
- **409** → `ConcurrencyConflictDialogComponent`, cu reîmprospătarea sloturilor;
- **400 cu codul `Session.DailyLimit`** (R4) → avertisment în modal;
- orice altă eroare → mesaj în modal.

Studentul care rezervă se trimite în header-ul `X-Student-Id`, la fel ca la `RateSession`. Până la stabilirea identității, rezervările se fac în numele studentului demo creat la pornire (`DEMO_STUDENT_ID`).

---

### ⏱️ Cosmin – Modulul **Ciclul de viață al sesiunii**

**Slice-uri:** `CancelSession`, `CompleteSession`, `GetMySessions`

**Backend**
- Mașina de stări a sesiunii: `Booked → Cancelled | LateCancelled | Completed`.
- Regula R3: anulare gratuită cu ≥ 12h înainte, altfel `LateCancelled`.
- `CompleteSession`: tranziția către `Completed` doar când este permis (după/în timpul intervalului, doar din starea validă).
- `GetMySessions`: listare pentru student și pentru tutor, cu filtrare pe status.
- Abstracție de timp (`IClock` / `TimeProvider`) pentru testabilitate.

**Frontend**
- Pagina „Sesiunile mele” (viitoare / trecute / anulate).
- Butoane Anulează / Marchează finalizată.
- Avertisment în UI când anularea ar fi tardivă.

**Teste**
- Unit tests cu **ceas fals** pe toate marginile regulii de 12h (11h59, 12h00, 12h01).
- Teste pentru tranziții de stare invalide.
- Teste de integrare pe cele 3 slice-uri.

**Ce învață:** reguli bazate pe timp, state machines, testare deterministă cu ceas injectat.

---

### ⭐ Valentin – Modulul **Descoperire & Feedback** (căutare clasică + rating)

**Slice-uri:** `SearchTutors`, `RateSession`

**Backend**
- `SearchTutors`: filtre (materie, interval de preț, **rating minim**, disponibilitate într-o dată/interval), paginare, sortare (`priceAsc`, `priceDesc`, `rating_desc`).
- `minRating` păstrează tutorii cu media ratingurilor ≥ valoarea cerută (tutorii fără rating sunt excluși); `rating_desc` ordonează descrescător după medie, iar la egalitate după preț.
- Aceasta este **baza de comparație („keyword”)** pentru evaluarea AI și fallback-ul din SemanticSearch – deci contractul răspunsului se stabilește împreună cu Andrei.
- `RateSession`: R5 (doar după `Completed`, o singură dată per sesiune), scor 1–5 + comentariu opțional.
- Agregare rating în `GetTutorById`: `averageRating`, `ratingsCount`, `ratingDistribution` (numărul de rating-uri pe fiecare stea) și ultimele 20 de recenzii (`reviews`: data sesiunii, scor, comentariu, numele studentului).
- `GetMySessions` întoarce pentru fiecare sesiune `hasRated`, `ratingScore`, `ratingNotes`, ca rating-ul să nu mai fie oferit a doua oară (evită 409).
- Rating-urile se citesc prin `IRatingRepository` (implementare SQLite).

**Frontend**
- Pagina de căutare cu filtre (materie, preț maxim, **rating minim** cu stele, dată), sortare (inclusiv „Highest rating”) și listă de rezultate (card tutor).
- Componenta de rating (stele + comentariu) accesibilă din sesiunile finalizate.
- Pe cardul unei sesiuni finalizate: buton „Rate Tutor” dacă nu a fost evaluată, altfel stelele acordate, nota (`4/5`) și comentariul; după evaluare, cardul se actualizează imediat, fără refresh. Dacă serverul răspunde 409 (deja evaluată), lista se reîncarcă automat.
- Pe profilul tutorelui: antet cu stele, notă medie și număr de recenzii, plus secțiunea „Reviews from students” (`TutorReviewsComponent`) cu distribuție pe stele în procente, lista cronologică a recenziilor și stare goală pentru tutorii fără recenzii. Stelele sunt afișate de `StarRatingComponent`.

**Teste**
- Teste pe combinații de filtre și cazuri limită (fără rezultate, filtre contradictorii, `minRating` la limită, tutori fără rating) și pe sortarea `rating_desc` cu paginare.
- Teste pentru R5 (rating dublu, rating pe sesiune ne-finalizată).
- Teste de integrare + un test de UI pe fluxul de căutare.
- Unit tests pe `GetMySessions` (`hasRated` pe sesiuni evaluate / neevaluate) și `GetTutorById` (medie, distribuție, limita de 20 de recenzii), plus teste de integrare, inclusiv pe forma JSON citită de frontend.
- Teste de componentă pentru `SessionCardComponent`, `MySessionsComponent`, `TutorProfileComponent`, `TutorReviewsComponent`, `StarRatingComponent` și bara de filtre.

**Ce învață:** interogări/filtre dinamice, paginare, reguli de unicitate, agregări; în plus contribuie la **etichetarea setului de evaluare** (vezi mai jos).

**Contract API pentru rating (Angular ↔ .NET):**
- `GET /api/tutors/search?minRating=4&sortBy=rating_desc` – filtrare și sortare după rating, combinabile cu `subject`, `maxPrice`, `date`.
- `GET /api/sessions/my?userId=...&role=Student` – fiecare sesiune are `hasRated`, `ratingScore`, `ratingNotes`.
- `GET /api/tutors/{id}` – `averageRating`, `ratingsCount`, `ratingDistribution` (cheile `1`–`5`) și `reviews`.
- `POST /api/tutors/{tutorId}/sessions/{sessionId}/rate` (header `X-Student-Id`) – **409** dacă sesiunea a fost deja evaluată.

---

### 🤖 Andrei – Modulul **AI SemanticSearch (Ollama)**

**Slice-uri:** `SemanticSearch` (modul AI)

**Backend**
- Client Ollama (HttpClient) către `/api/embed` – **de verificat în documentația versiunii de Ollama folosite**.
- Handler care, la salvarea profilului (evenimentul din modulul lui Emi), generează embedding-ul pentru `bio + subiecte` și îl stochează în SQLite ca **BLOB**.
- Endpoint `GET /api/tutors/semantic-search?q=...`: embed pentru întrebare → similaritate cosinus pe toți tutorii în memorie → **top 5**.
- **Fallback:** dacă Ollama nu răspunde (timeout/eroare), se folosește `SearchTutors` iar răspunsul conține `mode: "keyword"` (altfel `mode: "semantic"`).
- Alegerea modelului: testat `bge-m3` vs `nomic-embed-text` pe întrebări reale (verificat nume, dimensiune, licență în biblioteca Ollama).

**Evaluare (livrabil de sine stătător)**
- 20–30 perechi întrebare → tutorele corect, etichetate manual (se completează cu ajutorul întregii echipe, coordonat de Andrei, cu baza de keyword de la Valentin).
- Metrica: „tutorele corect e în top 3”, comparată cu căutarea keyword.
- Un mic raport cu rezultatele și concluziile pe model.

**Frontend**
- Bară de căutare în text liber („Descrie problema ta…”).
- Afișarea rezultatelor + indicator vizibil al modului (`semantic` / `keyword`) și mesaj la fallback.

**Teste**
- Unit tests pentru similaritatea cosinus și serializarea vectorilor în BLOB.
- Client Ollama **fals** (fake) pentru teste de integrare, inclusiv scenariul de fallback.
- Scriptul/testul de evaluare (top-3 accuracy) rulabil automat.

**Ce învață:** embeddings, similaritate vectorială, integrare cu un serviciu extern instabil, rezilență (fallback), evaluarea unui sistem AI.

---

## 4. Sarcini transversale (care le ia cine)

| Sarcină | Responsabil principal | Susținere |
|---|---|---|
| Structura soluției, convenții de cod, setup repo | Emi | toți |
| Schema SQLite, migrări, date de test (seed) | Emi | Razvan |
| Identitatea utilizatorului (simplă: student / tutor, ex. header sau login minimal – de decis) | Cosmin | Emi |
| Contractul comun al răspunsurilor (erori, ProblemDetails, 409) | Razvan | Valentin |
| Layout frontend, navigare, componente comune | Valentin | Cosmin |
| CI (build + teste la fiecare PR) | Cosmin | – |
| Setup Ollama local + instrucțiuni de rulare | Andrei | – |
| README final + demo | toți | Andrei coordonează |

---

## 5. Dependențe între module

```
Emi (Tutor, DateRange) ──► Razvan (BookSession) ──► Cosmin (Cancel/Complete/MySessions) ──► Valentin (RateSession)
        │                                                                                           
        ├──► Andrei (embedding la TutorSaved)                                                       
        └──► Valentin (SearchTutors) ──► Andrei (fallback + baseline evaluare)
```

Pe scurt: **Emi livrează primul** `DateRange` + `Tutor`; Razvan are nevoie de ele pentru rezervări; Cosmin și Valentin (partea de rating) au nevoie de `Session`; Andrei are nevoie de evenimentul de la Emi și de `SearchTutors` de la Valentin. Până apar dependențele reale, fiecare lucrează cu stub-uri/fakes.

---

## 6. Reguli de lucru propuse (pentru a învăța toți de toate)

- **Code review încrucișat** în cerc: Emi → Razvan → Cosmin → Valentin → Andrei → Emi. Fiecare e obligat să citească cod dintr-un domeniu diferit.
- **Pair programming** pe părțile grele: concurența (Razvan + Cosmin), integrarea Ollama (Andrei + Emi), etichetarea setului de evaluare (toți).
- **Prezentare scurtă** a fiecărui modul în echipă la final, ca să înțeleagă toți restul sistemului.
- **Definition of Done** per modul: backend + frontend + teste trecute în CI + review făcut + README scurt al modulului.

---

## 7. De decis împreună (înainte de primul sprint)

1. Stack tehnologic (backend / frontend) – domeniul sugerează .NET + SQLite, frontend la alegere.
2. Cum modelăm utilizatorii (autentificare simplă sau doar rol + id).
3. Modelul de embeddings (`bge-m3` vs `nomic-embed-text`) – în funcție de limba întrebărilor.
4. Formatul comun al erorilor și al răspunsurilor API.
5. Cum împărțim sprint-urile (pe module sau pe etape: fundație → reguli → UI → AI → evaluare).

## Licență

Proiectul este distribuit sub licența MIT. Textul complet este în fișierul [LICENSE](LICENSE).
