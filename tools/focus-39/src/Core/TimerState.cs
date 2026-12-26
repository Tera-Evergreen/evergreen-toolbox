using System.Text.Json.Serialization;

namespace Focus39;

public enum Phase { Focus, ShortBreak, LongBreak }
public enum Mode { Ready, Running, Paused }

public sealed record Preferences
{
    [JsonRequired] public int FocusMinutes { get; init; } = 25;
    [JsonRequired] public int ShortMinutes { get; init; } = 5;
    [JsonRequired] public int LongMinutes { get; init; } = 15;
    [JsonRequired] public int Scene { get; init; }
    [JsonRequired] public bool Sound { get; init; } = true;
    // Optional for saves predating desktop effects.
    public bool PlayerEffectsOnly { get; init; } = true;
    // Keep default settings compatible with readers that reject unknown fields.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideStartCue { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool HideCountdown { get; init; }
    public bool DisableSparkles { get; init; }
    public bool DisablePan { get; init; }
    public int SparkColor { get; init; }
    public string? CheerText { get; init; }
    [JsonRequired] public bool ReducedMotion { get; init; }
    [JsonRequired] public bool Pinned { get; init; }
    [JsonRequired] public bool Compact { get; init; }

    internal bool IsValid() => FocusMinutes is >= 1 and <= 120
        && ShortMinutes is >= 1 and <= 60 && LongMinutes is >= 1 and <= 60
        && Scene is >= 0 and <= 5 && SparkColor is >= 0 and <= 5
        && (CheerText is null || (CheerText.Length<=80 && !CheerText.Any(char.IsControl)
            && CheerText.IndexOfAny(['\u2028','\u2029'])<0));

    internal int Minutes(Phase phase) => phase switch
    {
        Phase.Focus => FocusMinutes,
        Phase.ShortBreak => ShortMinutes,
        Phase.LongBreak => LongMinutes,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };
}

public sealed class TimerState
{
    private long lastTick;
    private DateOnly day;

    public Phase Phase { get; private set; }
    public Mode Mode { get; private set; }
    public TimeSpan Remaining { get; private set; }
    public TimeSpan Duration { get; private set; }
    public int Cans { get; private set; }
    public int Today { get; private set; }
    public int TodayMinutes { get; private set; }
    public Preferences Settings { get; private set; } = new();

    public TimerState() => Reset();

    public void Start(long now)
    {
        if (Mode == Mode.Running) return;
        lastTick = now;
        Mode = Mode.Running;
    }

    public void Pause(long now)
    {
        if (Mode != Mode.Running) return;
        // Only Tick has the calendar date needed to settle a completion.
        var elapsed = Elapsed(now);
        if (elapsed >= Remaining) return;
        Remaining -= elapsed;
        Mode = Mode.Paused;
    }

    private TimeSpan Elapsed(long now) => now <= lastTick ? TimeSpan.Zero
        : TimeSpan.FromMilliseconds(Math.Min(now - lastTick, (long)Remaining.TotalMilliseconds));

    public void Reset()
    {
        Mode = Mode.Ready;
        Remaining = Duration = TimeSpan.FromMinutes(Settings.Minutes(Phase));
    }

    public void Select(Phase phase)
    {
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (Phase == phase) return;
        if (phase == Phase.Focus && Cans == 4) Cans = 0;
        Phase = phase;
        Reset();
    }

    public void Apply(Preferences settings)
    {
        if (!settings.IsValid()) throw new ArgumentOutOfRangeException(nameof(settings));
        Settings = settings;
        if (Mode == Mode.Ready) Reset();
    }

    public bool Tick(long now, DateTime localDate)
    {
        var current = DateOnly.FromDateTime(localDate);
        if (day != current)
        {
            day = current;
            Today = TodayMinutes = 0;
        }

        if (Mode != Mode.Running || now <= lastTick) return false;
        Remaining -= Elapsed(now);
        lastTick = now;
        if (Remaining > TimeSpan.Zero) return false;

        if (Phase == Phase.Focus)
        {
            Today++;
            TodayMinutes += (int)Duration.TotalMinutes;
            Cans++;
            Select(Cans == 4 ? Phase.LongBreak : Phase.ShortBreak);
        }
        else
        {
            Select(Phase.Focus);
        }
        return true;
    }

    internal Snapshot Capture() => new(Snapshot.CurrentVersion, Settings, Phase,
        Mode == Mode.Running ? Mode.Paused : Mode, (int)Duration.TotalMinutes,
        (int)Remaining.TotalMilliseconds, Cans, day, Today, TodayMinutes);

    internal static TimerState Restore(Snapshot data) => new()
    {
        Settings = data.Settings,
        Phase = data.Phase,
        Mode = data.Mode,
        Duration = TimeSpan.FromMinutes(data.DurationMinutes),
        Remaining = TimeSpan.FromMilliseconds(data.RemainingMilliseconds),
        Cans = data.Cans,
        day = data.Day,
        Today = data.Today,
        TodayMinutes = data.TodayMinutes
    };
}
