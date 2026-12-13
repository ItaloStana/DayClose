namespace DayClose.Api.Data;

public class AppSettings
{
    public int Id { get; set; } = 1;
    public decimal HourlyRateNormal { get; set; } = 22m;
    /// <summary>Reajustes: [{\"effectiveFrom\":\"2026-01\",\"rate\":24}] — vale do mês em diante até o próximo.</summary>
    public string HourlyRateHistoryJson { get; set; } = "[]";
    /// <summary>Ajuda de custo fixa somada na NF (R$).</summary>
    public decimal FixedExpenses { get; set; } = 150m;
    /// <summary>Percentual retido/pago na NF (0–100), aplicado sobre serviços.</summary>
    public decimal NfTaxPercent { get; set; }
    public string DefaultProject { get; set; } = "Implantação";
    /// <summary>JSON array de nomes para coluna U (ex.: ["Implantação","GMUD UC"]).</summary>
    public string ProjectPresetsJson { get; set; } = "[\"Implantação\"]";
    public string? MsalTokenCache { get; set; }
    public string? LastAdoPollUtc { get; set; }
}

public class SharePointWorkbook
{
    public int Id { get; set; }
  /// <summary>Nome exibido (ex. Italo 2026).</summary>
    public string Title { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    /// <summary>Link de compartilhamento para upload via Graph.</summary>
    public string ShareUrl { get; set; } = "";
    /// <summary>Abas yyyy-MM detectadas na planilha (JSON).</summary>
    public string SheetMonthsJson { get; set; } = "[]";
    /// <summary>Valor hora vigente desta planilha (NF).</summary>
    public decimal HourlyRateNormal { get; set; }
    public string HourlyRateHistoryJson { get; set; } = "[]";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class WorkDay
{
    public int Id { get; set; }
    public int SharePointWorkbookId { get; set; }
    public SharePointWorkbook SharePointWorkbook { get; set; } = null!;
    public DateOnly WorkDate { get; set; }
    public string? StartTime { get; set; }
    /// <summary>SharePoint col. F — saída para almoço.</summary>
    public string? LunchOutTime { get; set; }
    /// <summary>SharePoint col. G — retorno do almoço.</summary>
    public string? LunchInTime { get; set; }
    public string? EndTime { get; set; }
    public int BreakMinutes { get; set; }
    public string Status { get; set; } = "rascunho";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool? SharePointDoubled { get; set; }
    public decimal? SharePointHours { get; set; }
    public string? SharePointIds { get; set; }
    /// <summary>Coluna U — projeto do dia.</summary>
    public string? ProjectName { get; set; }
    public DateTimeOffset? SharePointSentAt { get; set; }
    public List<ClosedWorkItem> ClosedItems { get; set; } = [];
}

public class ClosedWorkItem
{
    public int Id { get; set; }
    public int WorkDayId { get; set; }
    public WorkDay WorkDay { get; set; } = null!;
    public int WiId { get; set; }
    public string Title { get; set; } = "";
    public string WorkItemType { get; set; } = "";
    public decimal? CompletedWork { get; set; }
    public decimal? OriginalEstimate { get; set; }
    public DateTimeOffset ClosedAt { get; set; }
    public bool IsEstimativa { get; set; }
}