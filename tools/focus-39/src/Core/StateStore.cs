using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Focus39;

internal sealed record Snapshot(int Version, Preferences Settings, Phase Phase, Mode Mode,
    int DurationMinutes, int RemainingMilliseconds, int Cans, DateOnly Day, int Today, int TodayMinutes)
{
    internal const int CurrentVersion = 1;

    internal bool IsValid() =>
        Version == CurrentVersion && Settings is not null && Settings.IsValid()
        && Enum.IsDefined(Phase) && Mode is Mode.Ready or Mode.Paused
        && DurationMinutes >= 1 && DurationMinutes <= (Phase == Phase.Focus ? 120 : 60)
        && RemainingMilliseconds > 0 && RemainingMilliseconds <= DurationMinutes * 60_000
        && (Mode != Mode.Ready || (DurationMinutes == Settings.Minutes(Phase)
            && RemainingMilliseconds == DurationMinutes * 60_000))
        && Cans is >= 0 and <= 4 && !(Phase == Phase.Focus && Cans == 4)
        // Allow even a repeated calendar day, but reject implausible or overflowing totals.
        && Today is >= 0 and <= 2880 && TodayMinutes <= 2880
        && TodayMinutes >= Today && TodayMinutes <= 120L * Today;
}

[JsonSourceGenerationOptions(RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Snapshot))]
internal partial class SaveJson : JsonSerializerContext;

public static class StateStore
{

    private enum Status { Missing, Valid, Damaged, Unsupported }

    public static TimerState Load(string path, out string? warning)
    {
        warning = null;
        try
        {
            path = LocalPath(path);
            var primary = Read(path, out var data);
            if (primary == Status.Valid) return TimerState.Restore(data!);
            var backup = Read(path + ".bak", out data);
            if (primary == Status.Unsupported || backup == Status.Unsupported)
                warning = "Unrecognized save format. Saving is disabled to protect your data.";
            else if (backup == Status.Valid)
                warning = "Recovered your last good backup.";
            else if (primary != Status.Missing || backup != Status.Missing)
                warning = "Could not recover your save. Using defaults.";
            if (backup == Status.Valid) return TimerState.Restore(data!);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            warning = "Could not read your save. Using defaults.";
        }
        return new TimerState();
    }

    public static bool Save(string path, TimerState state) => Save(path,state.Capture());

    // Capture on the caller's thread. Neither the clock nor the UI crosses threads.
    public static Task<bool> QueueSave(string path,TimerState state,Task previous)
    {
        var snapshot=state.Capture();
        return Task.Run(async () => {
            // Wait for ordering only. A failed or cancelled predecessor must not poison later checkpoints.
            await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return Save(path,snapshot);
        });
    }

    private static bool Save(string path, Snapshot snapshot)
    {
        string? temp = null;
        try
        {
            path = LocalPath(path);
            var primary = Read(path, out _);
            var backup = path + ".bak";
            if (primary == Status.Unsupported || Read(backup, out _) == Status.Unsupported)
                return false;

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var staging = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                temp = staging;
                JsonSerializer.Serialize(stream, snapshot, SaveJson.Default.Snapshot);
                stream.Flush(flushToDisk: true);
            }

            // Never rotate damaged bytes over the last known good checkpoint.
            if (primary == Status.Missing)
                File.Move(temp, path);
            else
                File.Replace(temp, path, primary == Status.Valid ? backup : path + ".corrupt");
            temp = null;
            return true;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return false;
        }
        finally
        {
            if (temp != null)
            {
                try { File.Delete(temp); }
                catch (Exception ex) when (IsFileError(ex)) { }
            }
        }
    }

    private static Status Read(string path, out Snapshot? data)
    {
        data = null;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 64 * 1024) return Status.Unsupported;
            using var json = JsonDocument.Parse(stream);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Status.Damaged;
            if (!root.TryGetProperty(nameof(Snapshot.Version), out var version)
                || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out int number) || number != Snapshot.CurrentVersion)
                return Status.Unsupported;

            data = root.Deserialize(SaveJson.Default.Snapshot);
            if (data?.Settings != null && !root.GetProperty("Settings").TryGetProperty("PlayerEffectsOnly",out _))
                data=data with { Settings=data.Settings with {PlayerEffectsOnly=true} };
            return data?.IsValid() == true ? Status.Valid : Status.Damaged;
        }
        catch (FileNotFoundException) { return Status.Missing; }
        catch (DirectoryNotFoundException) { return Status.Missing; }
        catch (JsonException) { return Status.Damaged; }
    }

    private static string LocalPath(string path)
    {
        string full = Path.GetFullPath(path);
        if (full.StartsWith(@"\\", StringComparison.Ordinal)
            || (OperatingSystem.IsWindows() && new DriveInfo(full).DriveType == DriveType.Network))
            throw new ArgumentException("A local file is required.", nameof(path));
        return full;
    }

    private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException
        or SecurityException or ArgumentException or NotSupportedException;
}
