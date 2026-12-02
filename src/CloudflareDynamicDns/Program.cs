using System.Runtime.InteropServices;
using CloudflareDynamicDns;
using CloudflareDynamicDns.Models;

Log.Info("Starting Cloudflare Dynamic DNS");

Config config;
try
{
    config = ConfigLoader.Load();
}
catch (Exception ex)
{
    Log.Error($"Configuration error: {ex.Message}");
    return 1;
}

using var cts = new CancellationTokenSource();

void OnStopSignal(PosixSignalContext context)
{
    context.Cancel = true;
    Log.Info($"Received {context.Signal}, stopping...");
    cts.Cancel();
}

using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnStopSignal);
using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnStopSignal);

var cloudflareDns = new CloudflareDns(config);
var mode = args.FirstOrDefault()?.ToLowerInvariant();

if (mode == "auth")
{
    return await Run(() => cloudflareDns.VerifyTokenAsync(cts.Token)) ? 0 : 1;
}

if (mode == "--once")
{
    return await Run(() => cloudflareDns.DynamicallyUpdateDnsRecordAsync(cts.Token)) ? 0 : 1;
}

Log.Info($"Checking {config.RecordName} every {config.CheckInterval}.");
await Run(() => cloudflareDns.DynamicallyUpdateDnsRecordAsync(cts.Token));

using var timer = new PeriodicTimer(config.CheckInterval);
try
{
    while (await timer.WaitForNextTickAsync(cts.Token))
    {
        await Run(() => cloudflareDns.DynamicallyUpdateDnsRecordAsync(cts.Token));
    }
}
catch (OperationCanceledException)
{
}

Log.Info("Stopped Cloudflare Dynamic DNS");
return 0;

async Task<bool> Run(Func<Task<bool>> action)
{
    try
    {
        return await action();
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        return false;
    }
    catch (Exception ex)
    {
        Log.Error($"Check failed: {ex.Message}");
        return false;
    }
}
