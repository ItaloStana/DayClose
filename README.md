# DayClose

**Repositório:** [github.com/ItaloStana/DayClose](https://github.com/ItaloStana/DayClose)

App **local** para fechar o dia de trabalho: ponto (início/fim), captura de Tasks/Bugs **Closed** no **Azure DevOps** e envio **manual** para planilha no **SharePoint** — com resumo que compara horas de expediente vs. *Completed Work*.

> Projeto de portfólio: integração ADO + Microsoft Graph, fluxo *human-in-the-loop* (nunca envia sem confirmação).

## Stack (v2 — em uso)

| Camada | Tecnologia |
|--------|------------|
| Front | **Next.js 15** (`web/`) — UI roxo estilo BriefyOS, Vercel |
| API | **ASP.NET Core 8** (`src/DayClose.Api/`) — Render (Docker) |
| Banco | **Neon Postgres** (`DATABASE_URL`) |
| Legado | Python FastAPI em `app/` (referência / Graph push) |

### Regras de NF (igual skill SharePoint)

- **P amarelo** na planilha → hora dobrada (R$ 2× o valor normal configurado).
- Horas do dia **rateadas igualmente** entre IDs nas colunas V–AA.
- **2º bug** (filho de bug ou 2º+ bug na mesma US) → **50%** da taxa do dia.
- Botão **Espelhar SharePoint** importa aba `YYYY-MM` (P, amarelo, IDs) para alimentar calendário e projeção.

## Estrutura

```
dayclose/
├── web/                 # Next.js (Vercel)
├── src/DayClose.Api/    # API .NET
├── DayClose.sln
├── app/                 # legado Python
├── render.yaml          # API Docker + Neon
└── vercel.json          # rootDirectory: web
```

### Rodar local

```powershell
# API (Neon ou Postgres local)
$env:DATABASE_URL = "postgresql://..."
$env:DAYCLOSE_AUTH_PASSWORD = "..."
$env:DAYCLOSE_SESSION_SECRET = "min-32-chars................"
dotnet run --project src/DayClose.Api

# Front
cd web
$env:NEXT_PUBLIC_DAYCLOSE_API_URL = "http://localhost:5080"
npm run dev
```

## Pré-requisitos

1. Python 3.10+
2. `AZURE_DEVOPS_PAT_INPART` (variável de ambiente do usuário)
3. Login Microsoft na **primeira** exportação ao SharePoint

## Executar

```powershell
cd C:\Users\Italo\dayclose
.\Run-DayClose.ps1
```

Abrir **http://127.0.0.1:8765**

- Poll ADO: a cada 5 min (`PONTO_ADO_POLL_SECONDS` para alterar)
- Banner de resumo: a partir de **19:30** ou ao abrir o app

## Fluxo

1. **Início/fim** do expediente → cálculo do ponto (almoço 12:00–13:00).
2. **ADO**: Task/Bug fechado por você → grava no dia (`ClosedDate`, UTC−3).
3. **Resumo**: ponto, soma CW, gap, lista (destaque se *estimativa* no título).
4. **SharePoint** (botão + confirmação): **P** = ponto, **V** = IDs; não envia soma de CW.

## Deploy na nuvem (front Vercel + API Render)

Arquitetura:

| Peça | Onde | URL típica |
|------|------|------------|
| UI (HTML/JS) | **Vercel** (`frontend/`) | `https://day-close.vercel.app` |
| API FastAPI + SQLite + poll ADO | **Render** | `https://dayclose.onrender.com` |

Não precisa de Supabase/Neon (SQLite no disco do Render).

### Render (API)

1. Web Service Python apontando para o repo (branch com o código).
2. Env vars:
   - `DAYCLOSE_AUTH_USER` / `DAYCLOSE_AUTH_PASSWORD` / `DAYCLOSE_SESSION_SECRET`
   - `DAYCLOSE_API_ONLY=1`
   - `DAYCLOSE_CORS_ORIGINS=https://SEU-PROJETO.vercel.app` (vírgula se tiver mais de um)
   - `AZURE_DEVOPS_PAT_INPART`
   - `DAYCLOSE_HEADLESS=1`
3. Health: `/api/health`

### Vercel (front)

1. Importar o mesmo repo; **Root Directory** = `frontend`
2. Env: `DAYCLOSE_API_URL=https://dayclose.onrender.com`
3. Build: `npm run build` (gera `config.js` com a URL da API)

Login na Vercel → token Bearer no `localStorage` → chamadas CORS para o Render.

## Licença

[MIT](LICENSE)

## Sugestão de topics (GitHub)

`fastapi` `sqlite` `azure-devops` `microsoft-graph` `sharepoint` `time-tracking` `portfolio-project`