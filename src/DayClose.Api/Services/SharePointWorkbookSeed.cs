using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public static class SharePointWorkbookSeed
{
    const string DefaultDownloadUrl =
        "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM?download=1";

    const string DefaultShareUrl =
        "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM";

    public static async Task EnsureDefaultAsync(AppDbContext db, IConfiguration config, CancellationToken ct = default)
    {
        if (await db.SharePointWorkbooks.AnyAsync(ct))
            return;

        var download = config["DAYCLOSE_SHAREPOINT_DOWNLOAD_URL"] ?? DefaultDownloadUrl;
        var share = config["DAYCLOSE_SHAREPOINT_SHARE_URL"] ?? DefaultShareUrl;
        db.SharePointWorkbooks.Add(new SharePointWorkbook
        {
            Title = "Italo 2026",
            DownloadUrl = download,
            ShareUrl = share,
            SheetMonthsJson = "[]",
        });
        await db.SaveChangesAsync(ct);
    }

    public static async Task<int> DefaultWorkbookIdAsync(AppDbContext db, CancellationToken ct)
    {
        var id = await db.SharePointWorkbooks.OrderBy(w => w.Id).Select(w => w.Id).FirstOrDefaultAsync(ct);
        return id > 0 ? id : 1;
    }
}