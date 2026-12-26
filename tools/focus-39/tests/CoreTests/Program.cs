using System.Text.Json.Nodes;
using Focus39;

var day = new DateTime(2026, 12, 20);
var minute = TimeSpan.FromMinutes(1);
var quick = new Preferences { FocusMinutes = 1, ShortMinutes = 1, LongMinutes = 1 };
var checks = 0;

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    checks++;
}

void FirstProof()
{
    var timer = new TimerState();
    Check(timer.Mode == Mode.Ready && timer.Phase == Phase.Focus && timer.Remaining == 25 * minute
        && timer.Cans == 0 && timer.Today == 0 && timer.TodayMinutes == 0, "fresh focus");
    Check(timer.Settings is { Scene: 0, Sound: true, ReducedMotion: false, Compact: false, Pinned: false },
        "default preferences");
    timer.Start(0);
    timer.Start(30_000);
    timer.Pause(61_000);
    Check(timer.Mode == Mode.Paused && timer.Remaining == new TimeSpan(0, 23, 59), "pause at 23:59");
    long now = 3_661_000;
    Check(!timer.Tick(now, day) && timer.Remaining == new TimeSpan(0, 23, 59), "paused for an hour");
    for (int i = 1; i <= 4; i++)
    {
        timer.Start(now);
        now += (long)timer.Remaining.TotalMilliseconds;
        Check(!timer.Tick(now - 1, day) && timer.Remaining == TimeSpan.FromMilliseconds(1), "last ms");
        Check(timer.Tick(now, day) && timer.Today == i && timer.TodayMinutes == i * 25
            && timer.Cans == i && timer.Mode == Mode.Ready, "one focus credit");
        Check(!timer.Tick(now, day) && timer.Today == i, "repeat tick");
        Check(timer.Phase == (i == 4 ? Phase.LongBreak : Phase.ShortBreak)
            && timer.Remaining == (i == 4 ? 15 : 5) * minute, "queued break");
        timer.Start(now);
        now += (long)timer.Remaining.TotalMilliseconds;
        Check(timer.Tick(now, day) && timer.Phase == Phase.Focus && timer.Mode == Mode.Ready
            && timer.Cans == i % 4 && timer.Today == i && timer.TodayMinutes == i * 25, "rest complete");
    }
}

void Actions()
{
    var timer = new TimerState();
    timer.Start(0);
    timer.Apply(quick);
    Check(timer.Duration == 25 * minute, "running duration frozen");
    timer.Pause(500);
    timer.Apply(quick with { FocusMinutes = 2 });
    Check(timer.Duration == 25 * minute && timer.Remaining.TotalMilliseconds == 1_499_500, "paused duration frozen");
    timer.Reset();
    Check(timer.Mode == Mode.Ready && timer.Duration == 2 * minute && timer.Today == 0, "reset uses new duration");
    timer.Apply(quick);
    for (int i = 1; i <= 4; i++)
    {
        timer.Start(0);
        timer.Apply(quick with { FocusMinutes = 3 });
        Check(timer.Tick(60_000, day) && timer.TodayMinutes == i, "credit original duration");
        timer.Apply(quick);
        timer.Select(Phase.LongBreak);
        timer.Start(60_000);
        timer.Tick(75_000, day);
        timer.Select(Phase.ShortBreak);
        Check(timer.Mode == Mode.Ready && timer.Remaining == minute && timer.Cans == i, "manual rest preserves cans");
        timer.Select(Phase.Focus);
        Check(timer.Cans == i % 4 && timer.Today == i, "skip rest");
    }
    timer.Start(0);
    timer.Tick(59_999, day);
    timer.Select(Phase.ShortBreak);
    Check(!timer.Tick(60_000, day) && timer.Today == 4 && timer.Cans == 0, "discard partial focus");
    foreach (var bad in new[] { quick with { FocusMinutes = 0 }, quick with { FocusMinutes = 121 },
        quick with { LongMinutes = 61 }, quick with { ShortMinutes = -1 }, quick with { Scene = 6 } })
    {
        try { timer.Apply(bad); throw new Exception("accepted invalid preferences"); }
        catch (ArgumentOutOfRangeException) { Check(timer.Settings == quick, "preserve settings"); }
    }
}

void Clock()
{
    var timer = new TimerState();
    timer.Apply(quick);
    timer.Start(100);
    timer.Tick(1_100, day);
    Check(!timer.Tick(1_100, day.AddHours(8)) && !timer.Tick(100, day)
        && timer.Remaining.TotalSeconds == 59, "clock adjustments");
    Check(timer.Tick(36_000_000, day) && !timer.Tick(72_000_000, day) && timer.Today == 1
        && timer.Phase == Phase.ShortBreak, "sleep cannot chain intervals");
    timer.Select(Phase.Focus);
    timer.Start(72_000_000);
    Check(timer.Tick(72_060_000, day.AddDays(1)) && timer.Today == 1
        && timer.TodayMinutes == 1 && timer.Cans == 2, "completion after midnight");
    Check(!timer.Tick(72_060_001, day.AddDays(2)) && timer.Today == 0 && timer.TodayMinutes == 0
        && timer.Cans == 2 && timer.Phase == Phase.ShortBreak, "idle midnight");
}

void Persistence(string path)
{
    var timer = StateStore.Load(path, out var warning);
    Check(warning == null && timer.Settings == new Preferences(), "missing profile");
    timer.Apply(quick);
    timer.Start(0);
    timer.Tick(60_000, day);
    timer.Start(60_000);
    timer.Tick(61_234, day);
    timer.Apply(new Preferences { Scene = 5, Compact = true, Pinned = true, Sound = false,
        ReducedMotion = true, FocusMinutes = 120, ShortMinutes = 60, LongMinutes = 60 });
    Check(StateStore.Save(path, timer) && timer.Mode == Mode.Running, "checkpoint without mutating");
    var restored = StateStore.Load(path, out warning);
    Check(warning == null && restored.Mode == Mode.Paused && restored.Phase == Phase.ShortBreak
        && restored.Duration == minute && restored.Remaining.TotalMilliseconds == 58_766
        && restored.Settings == timer.Settings && restored.Cans == 1 && restored.Today == 1
        && restored.TodayMinutes == 1, "round trip");
    Check(!restored.Tick(90_000_000, day) && restored.Remaining == timer.Remaining, "closed time ignored");
    restored.Start(90_000_000);
    Check(restored.Tick(90_058_766, day) && restored.Remaining == 120 * minute, "resume to new settings");
    Check(StateStore.Save(path, restored), "second checkpoint");
    File.WriteAllText(path + ".tmp", "{");
    Check(StateStore.Load(path, out warning).Mode == Mode.Ready && warning == null, "ignore interrupted staging");
    var good = File.ReadAllText(path + ".bak");
    File.WriteAllText(path, "{");
    restored = StateStore.Load(path, out warning);
    Check(warning != null && restored.Remaining == timer.Remaining, "recover previous checkpoint");
    Check(StateStore.Save(path, restored) && File.ReadAllText(path + ".bak") == good
        && File.ReadAllText(path + ".corrupt") == "{", "repair keeps backup");
    File.Delete(path);
    Check(StateStore.Load(path, out warning).Remaining == timer.Remaining && warning != null, "missing primary");
    File.Delete(path + ".bak");
    foreach (string invalid in new[] { "{", "null", "[]", "{\"Version\":1}" })
    {
        File.WriteAllText(path, invalid);
        Check(StateStore.Load(path, out warning).Settings == new Preferences() && warning != null, "bad JSON");
    }
    foreach (var key in new[] { "Cans", "RemainingMilliseconds", "DurationMinutes", "Today",
        "TodayMinutes", "Phase", "Mode", "FocusMinutes", "Scene", "ShortMinutes", "LongMinutes" })
    {
        var json = JsonNode.Parse(good)!;
        var owner = json["Settings"]![key] != null ? json["Settings"]! : json;
        owner[key] = -1;
        File.WriteAllText(path, json.ToJsonString());
        Check(StateStore.Load(path, out warning).Mode == Mode.Ready && warning != null, $"invalid {key}");
    }
    var legacy=JsonNode.Parse(good)!;
    legacy["Settings"]!.AsObject().Remove("PlayerEffectsOnly");
    string upgrade=path+".legacy";
    File.WriteAllText(upgrade,legacy.ToJsonString());
    var old=StateStore.Load(upgrade,out warning);
    Check(warning==null && old.Settings.PlayerEffectsOnly && old.Today==1 && old.Remaining==timer.Remaining, "recover pre-effects save");
    old.Apply(old.Settings with { PlayerEffectsOnly=false });
    Check(StateStore.Save(upgrade,old) && !StateStore.Load(upgrade,out warning).Settings.PlayerEffectsOnly, "desktop opt in persists");
    old.Apply(old.Settings with { PlayerEffectsOnly=true });
    Check(StateStore.Save(upgrade,old) && StateStore.Load(upgrade,out warning).Settings.PlayerEffectsOnly, "desktop opt out persists");
    Check(!old.Settings.HideStartCue && !old.Settings.HideCountdown, "legacy profiles enable both interval indicators");
    var savedFlags=JsonNode.Parse(File.ReadAllText(upgrade))!["Settings"]!.AsObject();
    Check(!savedFlags.ContainsKey("HideStartCue") && !savedFlags.ContainsKey("HideCountdown"),
        "default save remains readable by older players");
    foreach(var pair in new[]{(true,false),(false,true),(true,true),(false,false)})
    {
        old.Apply(old.Settings with { HideStartCue=pair.Item1, HideCountdown=pair.Item2 });
        Check(StateStore.Save(upgrade,old) && StateStore.Load(upgrade,out warning).Settings==old.Settings &&
            warning==null, "interval overlay preferences persist separately");
    }
    var incomplete = JsonNode.Parse(good)!;
    incomplete["Settings"]!.AsObject().Remove("Sound");
    File.WriteAllText(path, incomplete.ToJsonString());
    Check(StateStore.Load(path, out warning).Mode == Mode.Ready && warning != null, "missing preference");
    var overflow = JsonNode.Parse(good)!;
    overflow["Today"] = int.MaxValue;
    overflow["TodayMinutes"] = int.MaxValue;
    File.WriteAllText(path, overflow.ToJsonString());
    Check(StateStore.Load(path, out warning).Today == 0 && warning != null, "overflowing totals");
    const string future = "{\"Version\":2,\"extra\":true}";
    File.WriteAllText(path, future);
    var defaults = StateStore.Load(path, out warning);
    Check(warning != null && !StateStore.Save(path, defaults) && File.ReadAllText(path) == future, "protect future save");
    File.WriteAllText(path, good);
    File.WriteAllText(path + ".bak", future);
    Check(!StateStore.Save(path, timer) && File.ReadAllText(path + ".bak") == future, "protect future backup");
    File.Delete(path + ".bak");
    using var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
    Check(StateStore.Load(path, out warning).Today == 0 && warning != null
        && !StateStore.Save(path, timer), "locked file");
}

FirstProof();
Actions();
Clock();
var profile = Directory.CreateTempSubdirectory("Focus39Tests-");
try
{
    Persistence(Path.Combine(profile.FullName, "app", "state.json"));
    var queueFile=Path.Combine(profile.FullName,"queue.json");
    var writing=new TimerState();
    var gate=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    writing.Apply(quick with {Scene=1});
    var first=StateStore.QueueSave(queueFile,writing,gate.Task);
    writing.Apply(quick with {Scene=4});
    var second=StateStore.QueueSave(queueFile,writing,first);
    writing.Apply(quick with {Scene=5});
    Check(!second.IsCompleted && !File.Exists(queueFile),"writes wait for the previous writer");
    gate.SetResult();
    Check(await second && await first && StateStore.Load(queueFile,out _).Settings.Scene==4
        && StateStore.Load(queueFile+".bak",out _).Settings.Scene==1,"queued writes use immutable snapshots in order");
    Check(await StateStore.QueueSave(queueFile,writing,Task.FromException(new IOException())) &&
        StateStore.Load(queueFile,out _).Settings.Scene==5, "a failed predecessor does not block the next checkpoint");
    const string future="{\"Version\":77}";
    File.WriteAllText(queueFile,future);
    Check(!await StateStore.QueueSave(queueFile,writing,second) && File.ReadAllText(queueFile)==future,
        "background writer protects future saves");
    Check(!StateStore.Save(profile.FullName, new TimerState()), "cannot replace directory");
}
finally
{
    profile.Delete(recursive: true);
}
Console.WriteLine($"PASS: {checks} deterministic checks");
