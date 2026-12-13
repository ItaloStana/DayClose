using System.Collections.Concurrent;
using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Client;

namespace DayClose.Api.Services;

public class DeviceCodeRequiredException : Exception
{
    public string FlowId { get; }
    public string UserCode { get; }
    public string VerificationUri { get; }

    public DeviceCodeRequiredException(string flowId, string userCode, string verificationUri, string message)
        : base(message)
    {
        FlowId = flowId;
        UserCode = userCode;
        VerificationUri = verificationUri;
    }
}

public class MicrosoftGraphAuthService(IConfiguration config, AppDbContext db, ILogger<MicrosoftGraphAuthService> log)
{
    static readonly string[] Scopes = ["Files.ReadWrite.All", "offline_access"];
    static readonly ConcurrentDictionary<string, DeviceCodeResult> PendingFlows = new();

    readonly string _clientId = config["DAYCLOSE_MSAL_CLIENT_ID"] ?? "14d82eec-204b-4c3f-b4775babdac8a";

    public async Task<string> GetAccessTokenAsync(CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var app = BuildApp(settings.Id, settings.MsalTokenCache);

        var accounts = await app.GetAccountsAsync();
        if (accounts.Any())
        {
            try
            {
                var silent = await app.AcquireTokenSilent(Scopes, accounts.First()).ExecuteAsync(ct);
                await SaveCacheAsync(settings.Id, app);
                return silent.AccessToken;
            }
            catch (MsalUiRequiredException)
            {
                // device flow
            }
        }

        var flowId = Guid.NewGuid().ToString("N");
        try
        {
            var interactive = await app
                .AcquireTokenWithDeviceCode(
                    Scopes,
                    dcr =>
                    {
                        PendingFlows[flowId] = dcr;
                        throw new DeviceCodeRequiredException(
                            flowId,
                            dcr.UserCode,
                            dcr.VerificationUrl,
                            dcr.Message);
                    })
                .ExecuteAsync(ct);
            await SaveCacheAsync(settings.Id, app);
            return interactive.AccessToken;
        }
        catch (DeviceCodeRequiredException)
        {
            throw;
        }
    }

    public async Task CompleteDeviceFlowAsync(string flowId, CancellationToken ct)
    {
        if (!PendingFlows.TryRemove(flowId, out var flow))
            throw new InvalidOperationException("Fluxo Microsoft expirado. Tente enviar ao SharePoint de novo.");
        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var app = BuildApp(settings.Id, settings.MsalTokenCache);
        var result = await app
            .AcquireTokenWithDeviceCode(Scopes, _ => Task.FromResult(flow))
            .ExecuteAsync(ct);
        await SaveCacheAsync(settings.Id, app);
        if (string.IsNullOrEmpty(result.AccessToken))
            throw new InvalidOperationException("Falha ao obter token Microsoft.");
        log.LogInformation("Device code Microsoft concluído");
    }

    IPublicClientApplication BuildApp(int settingsId, string? cacheB64)
    {
        var app = PublicClientApplicationBuilder
            .Create(_clientId)
            .WithAuthority("https://login.microsoftonline.com/common")
            .Build();

        if (!string.IsNullOrEmpty(cacheB64))
        {
            try
            {
                app.UserTokenCache.SetBeforeAccess(args =>
                {
                    args.TokenCache.DeserializeMsalV3(Convert.FromBase64String(cacheB64));
                });
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Cache MSAL inválido");
            }
        }

        app.UserTokenCache.SetAfterAccess(args =>
        {
            if (!args.HasStateChanged)
                return;
            var b64 = Convert.ToBase64String(args.TokenCache.SerializeMsalV3());
            db.Settings.Where(s => s.Id == settingsId)
                .ExecuteUpdate(setters => setters.SetProperty(s => s.MsalTokenCache, b64));
        });

        return app;
    }

    async Task SaveCacheAsync(int settingsId, IPublicClientApplication app)
    {
        // SetAfterAccess persists; no-op hook for future
        await Task.CompletedTask;
    }
}