using System.Diagnostics;
using System.Text.Json;
using SteamFrame.Core;

namespace CodecSwapper;

/// <summary>
/// Controls the separately packaged, temporary AV1/8-bit Frame trial. It deliberately
/// does not share the legacy H.264 supervisor's status files or request protocol.
/// </summary>
internal sealed class Av1TrialController
{
    public const int TargetMbps = 100;
    public const int Fps = 120;

    private readonly string _packageDirectory;
    private readonly string _runtimeDirectory;
    private readonly string _sessionDirectory;
    private Process? _ownedProcess;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public Av1TrialController(string appDataRoot)
    {
        _packageDirectory = Path.Combine(AppContext.BaseDirectory, "CodecLab", "AV1");
        _runtimeDirectory = Path.Combine(AppContext.BaseDirectory, "CodecLab", "runtime");
        _sessionDirectory = Path.Combine(Path.GetFullPath(appDataRoot), "AV1TrialSession");
    }

    public bool IsPackaged(out string reason)
    {
        var required = new[]
        {
            Path.Combine(_runtimeDirectory, "python.exe"),
            Path.Combine(_packageDirectory, "codec_supervisor.py"),
            Path.Combine(_packageDirectory, "root_session.py"),
            Path.Combine(_packageDirectory, "Backend", "SteamFrameAV1Backend.dll"),
            Path.Combine(_packageDirectory, "Backend", "trial_control.exe"),
            Path.Combine(_packageDirectory, "Assets", "steam-frame-av1-lab.ko"),
            Path.Combine(_packageDirectory, "Assets", "decoder-source.zip")
        };
        var missing = required.FirstOrDefault(path => !File.Exists(path));
        if (missing is not null)
        {
            reason = "AV1 trial package is incomplete: " + Path.GetRelativePath(AppContext.BaseDirectory, missing) +
                ". Build the matching Frame decoder candidate and package with -IncludeExperimentalAV1.";
            return false;
        }
        reason = "";
        return true;
    }

    public Av1TrialSnapshot ReadStatus()
    {
        var path = Path.Combine(_sessionDirectory, "status.json");
        if (!File.Exists(path)) return Av1TrialSnapshot.NotStarted;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > 65536) throw new InvalidDataException("AV1 trial status is too large.");
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            var state = root.GetProperty("state").GetString() ?? "unknown";
            var codec = root.GetProperty("active_codec").GetString() ?? "Unknown";
            var message = root.GetProperty("message").GetString() ?? "AV1 trial status unavailable.";
            var pid = root.GetProperty("owner_pid").GetInt32();
            var created = root.GetProperty("owner_created_epoch").GetDouble();
            var updated = root.GetProperty("updated_epoch").GetDouble();
            var target = root.TryGetProperty("target_mbps", out var t) ? t.GetInt32() : TargetMbps;
            var fps = root.TryGetProperty("fps", out var f) ? f.GetInt32() : Fps;
            if (root.GetProperty("protocol_version").GetInt32() != 1 || pid <= 0 ||
                !double.IsFinite(created) || !double.IsFinite(updated) ||
                state is not ("starting" or "switching" or "ready" or "error" or "closed") ||
                codec is not ("HEVC" or "AV1" or "H.264" or "Unknown"))
                throw new InvalidDataException("AV1 trial status is incompatible.");
            var ownerAlive = ProcessMatchesOwner(pid, created);
            var heartbeatAge = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0 - updated;
            var closed = state == "closed";
            var orphaned = !closed && !ownerAlive;
            var stale = !closed && ownerAlive && (heartbeatAge > 6 || heartbeatAge < -2);
            var detail = stale
                ? "AV1 service heartbeat is stale. Do not start another trial; inspect the Frame and SteamVR before proceeding."
                : orphaned
                    ? "The AV1 service exited before confirming restoration. Do not start another trial until the Frame is checked and HEVC is restored."
                    : message;
            return new(state, codec, detail, pid, created, target, fps,
                Live: !closed && ownerAlive, Orphaned: orphaned, Stale: stale);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or
                                      InvalidOperationException or InvalidDataException or System.ComponentModel.Win32Exception)
        {
            return new("error", "Unknown",
                "AV1 trial status cannot be trusted (" + error.GetType().Name + "). Do not start another trial until the Frame is checked.",
                0, 0, TargetMbps, Fps, Live: false, Orphaned: true, Stale: true);
        }
    }

    public async Task<Av1TrialSnapshot> StartAsync(FramePreferences preferences, SteamPaths steamPaths,
        string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password) || password.Length > 256 ||
            password.Contains('\r') || password.Contains('\n'))
            throw new ArgumentException("Enter the Frame administrator password.", nameof(password));
        if (!IsPackaged(out var packageError)) throw new InvalidOperationException(packageError);
        if (preferences.SshHost != "10.35.78.1")
            throw new InvalidOperationException("The AV1 paired trial currently requires the dedicated Steam Frame dongle at 10.35.78.1. It does not use the 6 GHz router path.");
        if (!Path.IsPathFullyQualified(preferences.SshKey) || !File.Exists(preferences.SshKey) ||
            !Path.IsPathFullyQualified(preferences.SshKnownHosts) || !File.Exists(preferences.SshKnownHosts))
            throw new InvalidOperationException("Trusted SteamOS Devkit SSH key and known-hosts files are required.");

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var before = ReadStatus();
            if (before.Live || before.Orphaned || before.Stale)
                throw new InvalidOperationException(before.Message);
            if (before.State != "closed" && before.State != "not-started")
                throw new InvalidOperationException("The previous AV1 trial has not confirmed closure. Inspect the Frame before retrying.");

            Directory.CreateDirectory(_sessionDirectory);
            var configPath = Path.Combine(_sessionDirectory, "config-" + Guid.NewGuid().ToString("D") + ".json");
            var config = new
            {
                protocol_version = 1,
                initial_codec = "AV1",
                steam_root = steamPaths.SteamRoot,
                steamvr_root = steamPaths.SteamVrRoot,
                ssh_host = preferences.SshHost,
                ssh_key = Path.GetFullPath(preferences.SshKey),
                ssh_known_hosts = Path.GetFullPath(preferences.SshKnownHosts),
                target_mbps = TargetMbps,
                fps = Fps
            };
            await File.WriteAllTextAsync(configPath, JsonSerializer.Serialize(config), cancellationToken)
                .ConfigureAwait(false);

            var python = Path.Combine(_runtimeDirectory, "python.exe");
            var supervisor = Path.Combine(_packageDirectory, "codec_supervisor.py");
            var info = new ProcessStartInfo(python)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = _packageDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            info.ArgumentList.Add(supervisor);
            info.ArgumentList.Add("--service");
            info.ArgumentList.Add("--session-dir");
            info.ArgumentList.Add(_sessionDirectory);
            info.ArgumentList.Add("--config");
            info.ArgumentList.Add(configPath);
            _ownedProcess?.Dispose();
            _ownedProcess = Process.Start(info) ?? throw new InvalidOperationException("The AV1 trial companion did not start.");
            _ = DrainAsync(_ownedProcess.StandardOutput);
            _ = DrainAsync(_ownedProcess.StandardError);
            try
            {
                await _ownedProcess.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { password }))
                    .ConfigureAwait(false);
                await _ownedProcess.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
                throw new InvalidOperationException("AV1 authentication could not be submitted. The password was not saved.");
            }
            finally
            {
                _ownedProcess.StandardInput.Close();
                password = "";
            }
            return await WaitForAsync(_ownedProcess.Id, ready: true, TimeSpan.FromMinutes(3), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            password = "";
            _gate.Release();
        }
    }

    public async Task<Av1TrialSnapshot> CloseAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var status = ReadStatus();
            if (status.State == "closed" || status.State == "not-started") return status;
            if (!status.Live) throw new InvalidOperationException(status.Message);
            var id = Guid.NewGuid().ToString("D");
            var directory = Path.Combine(_sessionDirectory, "requests");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "request-" + id + ".json");
            var temporary = path + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(new
            {
                protocol_version = 1, id, action = "close"
            }), cancellationToken).ConfigureAwait(false);
            File.Move(temporary, path, false);
            return await WaitForAsync(status.OwnerPid, ready: false, TimeSpan.FromMinutes(3), cancellationToken)
                .ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    public void RequestCloseNoWait()
    {
        try
        {
            var status = ReadStatus();
            if (!status.Live) return;
            var id = Guid.NewGuid().ToString("D");
            var directory = Path.Combine(_sessionDirectory, "requests");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "request-" + id + ".json");
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(new
            {
                protocol_version = 1, id, action = "close"
            }));
            File.Move(temporary, path, false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The supervised session still has its own bounded expiry and rollback path.
        }
    }

    private async Task<Av1TrialSnapshot> WaitForAsync(int ownerPid, bool ready, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var status = ReadStatus();
            if (status.OwnerPid == ownerPid)
            {
                if (ready && status.State == "ready") return status;
                if (!ready && status.State == "closed") return status;
                if (status.State == "error")
                    throw new InvalidOperationException(status.Message);
            }
            if (_ownedProcess is { HasExited: true } && status.State != "closed")
                throw new InvalidOperationException("AV1 companion exited before confirming the requested state. Check the session status and Frame rollback.");
            await Task.Delay(400, cancellationToken).ConfigureAwait(false);
        }
        throw new TimeoutException(ready
            ? "The AV1 trial did not reach a verified streaming state. Check its status and the Frame rollback before retrying."
            : "The AV1 trial has not confirmed stock HEVC restoration. Leave SteamVR closed and inspect the Frame before retrying.");
    }

    private static bool ProcessMatchesOwner(int pid, double createdEpoch)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (process.HasExited) return false;
            var actual = new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0;
            return Math.Abs(actual - createdEpoch) <= 2;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or
                                      System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static async Task DrainAsync(StreamReader reader)
    {
        try { await reader.ReadToEndAsync().ConfigureAwait(false); }
        catch (Exception error) when (error is IOException or ObjectDisposedException) { }
    }
}

internal sealed record Av1TrialSnapshot(
    string State, string ActiveCodec, string Message, int OwnerPid, double OwnerCreatedEpoch,
    int TargetMbps, int Fps, bool Live, bool Orphaned, bool Stale)
{
    public bool Busy => Live && State is "starting" or "switching";
    public static Av1TrialSnapshot NotStarted { get; } =
        new("not-started", "Unknown", "No AV1 trial has been started.", 0, 0,
            Av1TrialController.TargetMbps, Av1TrialController.Fps, false, false, false);
}
