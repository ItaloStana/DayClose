# DayClose

**Repositório:** [github.com/ItaloStana/DayClose](https://github.com/ItaloStana/DayClose)

App **local** para fechar o dia de trabalho: ponto (início/fim), captura de Tasks/Bugs **Closed** no **Azure DevOps** e envio **manual** para planilha no **SharePoint** — com resumo que compara horas de expediente vs. *Completed Work*.

> Projeto de portfólio: integração ADO + Microsoft Graph, fluxo *human-in-the-loop* (nunca envia sem confirmação).

## Stack

- Python 3.10+, FastAPI, SQLite
- Azure DevOps (WIQL + Work Items Batch)
- Microsoft Graph (upload `.xlsx`)
- UI estática servida localmente

## Estrutura

```
dayclose/
├── Run-DayClose.ps1
├── requirements.txt
├── app/
│   ├── main.py
│   ├── db.py
│   ├── ado_poll.py
│   ├── excel_sync.py
│   ├── summary.py
│   ├── timeutil.py
│   └── config.py
├── static/
└── data/          # criado na 1ª execução (gitignored)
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

## Deploy na nuvem (URL sem rodar local)

**Recomendado: [Render](https://render.com)** — um serviço Python com disco persistente (SQLite + token Microsoft). **Não precisa** de Supabase/Neon para o seu caso (app só seu).

1. No Render: **New → Blueprint** e aponte para `ItaloStana/DayClose` (usa `render.yaml`), **ou** Web Service manual com o mesmo `startCommand`.
2. Variáveis de ambiente (obrigatórias na nuvem):
   - `DAYCLOSE_AUTH_USER` — seu usuário de login
   - `DAYCLOSE_AUTH_PASSWORD` — senha forte
   - `DAYCLOSE_SESSION_SECRET` — string longa aleatória (ex. 32+ caracteres)
   - `AZURE_DEVOPS_PAT_INPART` — mesmo PAT local (marcar *Secret*)
3. Acesse `https://seu-servico.onrender.com` → tela de **login** → app em `/app`.

Na **primeira** exportação SharePoint na nuvem, o app mostra **código Microsoft** (device flow); depois o token fica no disco `/var/data`.

**Vercel:** só faria sentido para uma **landing page** estática; a API FastAPI + SQLite + poll contínuo ficam no **Render**, não na Vercel.

## Licença

[MIT](LICENSE)

## Sugestão de topics (GitHub)

`fastapi` `sqlite` `azure-devops` `microsoft-graph` `sharepoint` `time-tracking` `portfolio-project`