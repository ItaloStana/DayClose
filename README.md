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

## Licença

[MIT](LICENSE)

## Sugestão de topics (GitHub)

`fastapi` `sqlite` `azure-devops` `microsoft-graph` `sharepoint` `time-tracking` `portfolio-project`