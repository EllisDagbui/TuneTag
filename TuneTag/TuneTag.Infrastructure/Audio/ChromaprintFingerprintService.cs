using System.Diagnostics;
using System.Text.Json;
using TuneTag.Core.Interfaces;

namespace TuneTag.Infrastructure.Audio;

/// <summary>
/// Generates Chromaprint acoustic fingerprints locally using fpcalc.exe without
/// uploading audio files to any external service.
/// </summary>
public sealed class ChromaprintFingerprintService : IFingerprintService
{
    private readonly Func<string> _resolveFpcalcPath;
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(30);

    public ChromaprintFingerprintService(Func<string> resolveFpcalcPath)
    {
        _resolveFpcalcPath = resolveFpcalcPath;
    }

    public async Task<FingerprintResult> GenerateFingerprintAsync(string filePath, CancellationToken ct = default)
    {
        if (!File.Exists(filePath))
        {
            return new FingerprintResult(false, null, 0, "Audio file not found.");
        }

        string fpcalcPath = ResolveFpcalcPath(_resolveFpcalcPath());
        if (string.IsNullOrWhiteSpace(fpcalcPath))
        {
            return new FingerprintResult(
                false,
                null,
                0,
                "Chromaprint (fpcalc.exe) was not found. Place fpcalc.exe in the TuneTag application folder or configure its path in Settings.");
        }

        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fpcalcPath,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("-json");
        process.StartInfo.ArgumentList.Add(filePath);

        try
        {
            if (!process.Start())
            {
                return new FingerprintResult(false, null, 0, "Failed to start Chromaprint fingerprinting process.");
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(ProcessTimeout);

            Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);

            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
            string stdout = await stdoutTask.ConfigureAwait(false);
            string stderr = await stderrTask.ConfigureAwait(false);

            if (process.ExitCode != 0)
            {
                string detail = string.IsNullOrWhiteSpace(stderr) ? $"Exit code {process.ExitCode}" : stderr.Trim();
                return new FingerprintResult(false, null, 0, $"Chromaprint could not decode audio file: {detail}");
            }

            using var doc = JsonDocument.Parse(stdout);
            string? fp = doc.RootElement.TryGetProperty("fingerprint", out var fpProp) ? fpProp.GetString() : null;
            double dur = doc.RootElement.TryGetProperty("duration", out var durProp) ? durProp.GetDouble() : 0;

            if (string.IsNullOrWhiteSpace(fp))
            {
                return new FingerprintResult(false, null, dur, "Chromaprint returned an empty fingerprint.");
            }

            return new FingerprintResult(true, fp, dur, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(process);
            return new FingerprintResult(false, null, 0, "Audio fingerprinting timed out after 30 seconds.");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }
        catch (Exception ex)
        {
            TryKill(process);
            return new FingerprintResult(false, null, 0, $"Fingerprinting failed: {ex.Message}");
        }
    }

    public static string ResolveFpcalcPath(string? configured)
    {
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return Path.GetFullPath(configured);
        }

        string appLocal = Path.Combine(AppContext.BaseDirectory, "fpcalc.exe");
        if (File.Exists(appLocal))
        {
            return appLocal;
        }

        string? processDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrWhiteSpace(processDir))
        {
            string besideExe = Path.Combine(processDir, "fpcalc.exe");
            if (File.Exists(besideExe))
            {
                return besideExe;
            }
        }

        string localAppData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TuneTag",
            "fpcalc.exe");
        if (File.Exists(localAppData))
        {
            return localAppData;
        }

        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = dir.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;
                string candidate = Path.Combine(trimmed, "fpcalc.exe");
                if (File.Exists(candidate)) return candidate;
                string unixCandidate = Path.Combine(trimmed, "fpcalc");
                if (File.Exists(unixCandidate)) return unixCandidate;
            }
        }

        return string.Empty;
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore termination race conditions
        }
    }
}
