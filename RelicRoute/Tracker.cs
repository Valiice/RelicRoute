using Dalamud.Game.Chat;
using Dalamud.Game.DutyState;
using Dalamud.Game.Text.SeStringHandling;
using RelicRoute.Core;

namespace RelicRoute;

internal sealed class Tracker : IDisposable
{
    private const uint BonusAether = 11142;
    private const uint Aether = 11143;
    private const uint AetherwellFull = 11144;
    private const uint FirstAetherwell = 16551;
    private const int AetherwellSize = 10000;
    private const string PhantomId = "phantom";
    private const string Density = "density";
    private const ushort GainColour = 45;
    private const ushort TotalColour = 500;
    private static readonly string[] Aetherwells = ["green", "red", "blue", "yellow"];
    private static readonly TimeSpan WeaponUpdateDelay = TimeSpan.FromSeconds(1);

    private static readonly Dictionary<string, (string Relic, int Stage)> WeaponCounters = new()
    {
        ["light"] = ("zodiac", 4),
        ["mahatmaPoints"] = ("zodiac", 6),
        [Density] = ("anima", 5),
    };

    private static readonly uint[] Earnings = [GameState.Poetics, GameState.Mathematics, GameState.StormSeals, GameState.AlliedSeals, GameState.BicolorGemstones];

    private readonly RelicData data;
    private readonly Configuration config;
    private readonly FateWatch fates;
    private readonly Dictionary<uint, int> balances = [];
    private (uint Duty, DateTime At) dutyStarted;
    private string lastQuests = string.Empty;
    private bool disposed;

    public Tracker(RelicData data, Configuration config, FateWatch fates)
    {
        this.data = data;
        this.config = config;
        this.fates = fates;
        this.Relic = data.Relics[0];
        Services.ClientState.Login += this.OnLogin;
        Services.ClientState.Logout += this.OnLogout;
        Services.ClientState.TerritoryChanged += this.OnTerritoryChanged;
        Services.DutyState.DutyStarted += this.OnDutyStarted;
        Services.DutyState.DutyCompleted += this.OnDutyCompleted;
        Services.ChatGui.LogMessage += this.OnLogMessage;
    }

    public event Action? Refreshed;

    public Relic Relic { get; private set; }

    public uint Job { get; private set; }

    public int Owned { get; private set; } = -1;

    // The furthest step the game knows about, unlike a step the player ticked.
    public int Held { get; private set; } = -1;

    public Snapshot Snapshot { get; private set; } = new();

    public IReadOnlyList<StagePlan> Plans { get; private set; } = [];

    public ActiveBook? Book { get; private set; }

    // Shows a book that is not active in the game, for testing.
    public ActiveBook? PreviewBook { get; set; }

    // The book in progress, when it belongs to the job that is selected.
    public ActiveBook? OwnBook => this.Book is { } book && IsFor(book, this.Relic, this.Job) ? book : null;

    public bool NeedsEquip { get; private set; }

    // Paladins do some books with the shield, so the book decides which piece has to be worn.
    public uint CurrentWeapon => this.OwnBook is { Weapon: not 0 } book ? book.Weapon
        : this.Owned >= 0 ? this.Relic.Stages[this.Owned].Weapons[this.Job][0] : 0;

    public SonarLink Sonar { get; } = new();

    public Pace Pace => this.Progress.Pace;

    public static int Today => DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;

    private static bool Ready => Services.PlayerState.IsLoaded;

    private bool OnJob => Services.PlayerState.ClassJob.RowId == this.Job;

    private CharacterProgress Progress
    {
        get
        {
            if (!this.config.Characters.TryGetValue(Services.PlayerState.ContentId, out var progress))
                this.config.Characters[Services.PlayerState.ContentId] = progress = new CharacterProgress();
            return progress;
        }
    }

    public void Select(string relic, uint job)
    {
        this.config.SelectedRelic = relic;
        this.config.SelectedJob = job;
        this.config.Save();
        this.Refresh();
    }

    public void SetRoute(string route)
    {
        this.config.Route = route;
        this.Save();
    }

    public void Choose(TaskPlan task, Source source)
    {
        this.Progress.Choices[task.Key] = source.Name;
        this.Save();
    }

    public void SetTick(string key, bool done)
    {
        if (done)
            this.Progress.Ticks.Add(key);
        else
            this.Progress.Ticks.Remove(key);
        this.Save();
    }

    public void SetCounter(TaskPlan task, int value)
    {
        this.Progress.Counters[Planner.CounterKey(this.Relic, this.Job, task.Task)] = Math.Clamp(value, 0, task.Task.Count);
        this.Save();
    }

    public void SetOwned(int stage)
    {
        this.Progress.OwnedStages[OwnedKey(this.Relic, this.Job)] = stage;
        this.Save();
    }

    public bool IsPicked(ushort fate) => this.config.WatchedFates.Contains(fate);

    public void ToggleFate(ushort fate)
    {
        if (!this.config.WatchedFates.Remove(fate))
            this.config.WatchedFates.Add(fate);
        this.Save();
    }

    public void Refresh()
    {
        if (!Ready || this.disposed)
            return;

        this.RecordEarnings();
        this.PickDefaults();
        this.Book = this.PreviewBook ?? GameState.ReadBook(this.data.Books);
        this.TickFinishedBook();
        (this.Owned, this.Snapshot, this.Plans) = this.PlanFor(this.Relic, this.Job);
        this.Held = Planner.ReachedStage(this.Relic, this.Job, this.Snapshot);
        this.NeedsEquip = this.IsWeaponMissing();
        this.TraceQuests();
        this.fates.Watch(this.NeededFates());
        this.Refreshed?.Invoke();
    }

    public void SimulateGain(uint logMessage)
    {
        if (WeaponProgress.FromLogMessage(logMessage) is { } gain)
            this.OnWeaponGain(gain);
    }

    public void SimulateDuty(uint duty)
    {
        this.TickDuty(duty);
        this.Save();
    }

    public void Dispose()
    {
        this.disposed = true;
        Services.ChatGui.LogMessage -= this.OnLogMessage;
        Services.DutyState.DutyCompleted -= this.OnDutyCompleted;
        Services.DutyState.DutyStarted -= this.OnDutyStarted;
        Services.ClientState.TerritoryChanged -= this.OnTerritoryChanged;
        Services.ClientState.Logout -= this.OnLogout;
        Services.ClientState.Login -= this.OnLogin;
    }

    private bool IsWeaponMissing() =>
        this.Plans.Count > 0
        && this.Plans[0].Tasks.Any(t => t is { Done: false, Task.Equip: true })
        && this.Owned >= 0
        && !GameState.IsEquipped(this.CurrentWeapon);

    // A previewed book has no weapon and shows for every Zodiac job.
    private static bool IsFor(ActiveBook book, Relic relic, uint job) =>
        book.Weapon == 0 ? relic.Id == WeaponCounters["light"].Relic : relic.Stages.Any(s => s.Weapons.GetValueOrDefault(job, []).Contains(book.Weapon));

    // Raw quest progress next to the step the plugin shows, to check the two against each other after a real run.
    private void TraceQuests()
    {
        if (!Diagnostics.Enabled)
            return;
        var quests = this.Snapshot.Quests.Select(q => $"{q.Key} step {q.Value.Step} variables {Convert.ToHexString(q.Value.Variables)}");
        Diagnostics.Changed(ref this.lastQuests, $"{this.Relic.Id} job {this.Job} held {this.Held}, density {AnimaGlass.Density}, books {string.Join(' ', this.Snapshot.BooksDone)}, quests: {string.Join("; ", quests)}");
    }

    private static string OwnedKey(Relic relic, uint job) => $"{relic.Id}/{job}";

    private void Save()
    {
        this.config.Save();
        this.Refresh();
    }

    private void TickFinishedBook()
    {
        if (this.Book is not { Finished: true } book || Planner.BookKey(this.data.Relics, book.Weapon, book.Book.Id) is not { } key || !this.Progress.Ticks.Add(key))
            return;
        Diagnostics.Event($"book finished: {key}");
        this.config.Save();
    }

    private void TickDuty(uint duty)
    {
        var ticks = Planner.ChecksFinishedIn(this.data.Relics, duty, Services.PlayerState.ClassJob.RowId, GameState.IsActive).ToList();
        if (ticks.Count == 0)
            return;
        Diagnostics.Event($"duty {duty} ticks {string.Join(", ", ticks)}");
        this.Progress.Ticks.UnionWith(ticks);
    }

    private void RecordEarnings()
    {
        var earned = false;
        foreach (var currency in Earnings)
        {
            var now = GameState.CurrencyCount(currency);
            // The game reports 0 while a character is still loading.
            if (this.balances.TryGetValue(currency, out var before) && before > 0 && now > before)
            {
                this.Pace.Earn(currency, now - before, Today);
                Diagnostics.Event($"earned {now - before} of currency {currency}");
                earned = true;
            }

            this.balances[currency] = now;
        }

        if (earned)
            this.config.Save();
    }

    private void PickDefaults()
    {
        var current = Services.PlayerState.ClassJob.RowId;
        this.Relic = this.data.Relics.FirstOrDefault(r => r.Id == this.config.SelectedRelic) ?? this.StartedRelic(current);
        var jobs = this.Relic.Stages[0].Weapons;
        this.Job = jobs.ContainsKey(this.config.SelectedJob) ? this.config.SelectedJob
            : jobs.ContainsKey(current) ? current
            : jobs.Keys.First();
    }

    private Relic StartedRelic(uint job)
    {
        foreach (var relic in this.data.Relics)
        {
            var owned = relic.Stages.ToList().FindLastIndex(s => s.Weapons.TryGetValue(job, out var weapons) && weapons.Any(GameState.Owns));
            if (owned >= 0 && owned < relic.Stages.Count - 1)
                return relic;
        }

        return this.data.Relics[^1];
    }

    private (int Owned, Snapshot Snapshot, IReadOnlyList<StagePlan> Plans) PlanFor(Relic relic, uint job)
    {
        var progress = this.Progress;
        var snapshot = GameState.Read(relic, job, progress);
        var held = Planner.ReachedStage(relic, job, snapshot);
        var remembered = progress.OwnedStages.GetValueOrDefault(OwnedKey(relic, job), -1);
        var owned = Math.Max(held, remembered);
        if (held > remembered)
        {
            progress.OwnedStages[OwnedKey(relic, job)] = held;
            this.config.Save();
        }

        ReadCounters(relic, job, owned, snapshot, progress);
        if (owned >= 0 && owned + 1 < relic.Stages.Count && relic.Stages[owned + 1].Tasks.Any(t => t.Checks.Any(c => c.Book != 0)))
        {
            snapshot.BooksDone.UnionWith(GameState.BooksDone(relic.Stages[owned].Weapons[job]));
            snapshot.ActiveBook = this.Book is { } book && IsFor(book, relic, job) ? book.Book.Id : 0;
        }

        return (owned, snapshot, Planner.Plan(relic, job, owned, snapshot, this.config.Route, progress.Choices));
    }

    private static void ReadCounters(Relic relic, uint job, int owned, Snapshot snapshot, CharacterProgress progress)
    {
        foreach (var task in relic.Stages.SelectMany(s => s.Tasks))
        {
            if (task.Counter is not null)
                snapshot.Counters[task.Counter] = progress.Counters.GetValueOrDefault(Planner.CounterKey(relic, job, task));
        }

        if (relic.Id == PhantomId)
            snapshot.Counters["paste"] = GameState.PasteDelivered();
        // The game tracks one density at a time, for the job that has the quest.
        if (relic.Id == WeaponCounters[Density].Relic && snapshot.Quests.ContainsKey(relic.Stages[WeaponCounters[Density].Stage + 1].TurnIn!.Quest) && AnimaGlass.Density is > 0 and { } density)
        {
            snapshot.Counters[Density] = density;
            snapshot.Exact.Add(Density);
        }

        if (relic.Id != WeaponCounters["light"].Relic || owned < 0)
            return;

        var value = GameState.WeaponValue(relic.Stages[owned].Weapons[job][0]);
        if (owned == WeaponCounters["light"].Stage)
        {
            snapshot.Counters["light"] = value;
        }
        else if (owned == WeaponCounters["mahatmaPoints"].Stage)
        {
            (snapshot.Counters["mahatma"], snapshot.Counters["mahatmaPoints"]) = WeaponProgress.Mahatma(value);
        }
    }

    private IEnumerable<FateSpot> NeededFates()
    {
        foreach (var fate in this.data.Fates)
        {
            if (this.config.WatchedFates.Contains(fate.Id))
                yield return fate;
        }

        if (this.Book is { } active)
        {
            for (var i = 0; i < active.Book.Fates.Count; i++)
            {
                if (active.FatesDone[i])
                    continue;
                yield return active.Book.Fates[i];
                if (active.Book.Fates[i].After is { } first)
                    yield return first;
            }
        }

        foreach (var fate in this.Plans.Take(1).SelectMany(p => p.Tasks).Where(t => !t.Done).SelectMany(t => t.Source?.Fates ?? []))
            yield return fate;
    }

    private void OnLogin()
    {
        this.balances.Clear();
        Services.Framework.RunOnTick(this.Refresh, TimeSpan.FromSeconds(5));
    }

    // Without this, clicks after logging out would be saved for nobody and the next character's tomestones would count as earned.
    private void OnLogout(int type, int code)
    {
        this.balances.Clear();
        this.Job = 0;
    }

    private void OnTerritoryChanged(uint territory)
    {
        // Joining a duty in progress has no start, so an older start must not be used for its length.
        this.dutyStarted = default;
        Services.Framework.RunOnTick(this.Refresh, WeaponUpdateDelay);
    }

    private void OnDutyStarted(IDutyStateEventArgs args)
    {
        var duty = args.ContentFinderCondition.RowId;
        this.dutyStarted = (duty, DateTime.UtcNow);
        this.Refresh();
        if (!this.OnJob || !this.NeedsEquip || !this.Plans[0].Tasks.Any(t => !t.Done && t.Task.Equip && t.Task.IsDoneIn(duty)))
            return;
        Diagnostics.Event($"duty {duty} started without the weapon");
        Services.ToastGui.ShowError("Equip your relic before the last boss dies, or this run will not count.");
    }

    private void OnDutyCompleted(IDutyStateEventArgs args)
    {
        var duty = args.ContentFinderCondition.RowId;
        this.Refresh();
        Diagnostics.Event($"duty {duty} completed, {this.Relic.Id} job {this.Job} stage {this.Owned}, weapon equipped {!this.NeedsEquip}");
        if (this.dutyStarted.Duty == duty)
        {
            this.Pace.Finish(duty, (DateTime.UtcNow - this.dutyStarted.At).TotalMinutes, Today);
            this.dutyStarted = default;
        }

        this.TickDuty(duty);
        this.Save();
    }

    private void OnLogMessage(ILogMessage message)
    {
        var id = message.LogMessageId;
        if (WeaponProgress.FromLogMessage(id) is { } gain)
        {
            Diagnostics.Event($"log message {id}: {gain.Counter} +{gain.Amount}");
            Services.Framework.RunOnTick(() => this.OnWeaponGain(gain), WeaponUpdateDelay);
        }
        else if (id is BonusAether or Aether or AetherwellFull)
        {
            message.TryGetIntParameter(0, out var well);
            message.TryGetIntParameter(1, out var amount);
            Diagnostics.Event($"log message {id}: aetherwell {well}, amount {amount}");
            this.OnAether(well - (int)FirstAetherwell, id == AetherwellFull ? AetherwellSize : amount);
        }
    }

    private void OnWeaponGain(Gain gain)
    {
        if (this.disposed)
            return;
        var (relicId, stage) = WeaponCounters[gain.Counter];
        var relic = this.data.Relics.First(r => r.Id == relicId);
        var job = Services.PlayerState.ClassJob.RowId;
        if (!relic.Stages[stage].Weapons.TryGetValue(job, out var weapons))
            return;

        // Kept as well in case a game patch hides the exact number.
        if (gain.Counter == Density)
        {
            var key = Planner.CounterKey(relic, job, gain.Counter);
            this.Progress.Counters[key] = this.Progress.Counters.GetValueOrDefault(key) + gain.Amount;
            this.config.Save();
        }

        var task = this.PlanFor(relic, job).Plans.SelectMany(p => p.Tasks).FirstOrDefault(t => t.Task.Counter == gain.Counter);
        if (Diagnostics.Enabled)
            Diagnostics.Event($"{gain.Counter} +{gain.Amount}, weapon value {GameState.WeaponValue(weapons[0])}, glass {AnimaGlass.Density}, anima quest {GameState.AnimaQuestState()}, now {task?.Have} of {task?.Need}");
        if (task is not null)
            PrintGain(task, gain.Amount);

        this.Refresh();
    }

    public static void PrintGain(TaskPlan task, int amount)
    {
        var runs = task.Runs(new Source(string.Empty, string.Empty) { Yield = amount });
        Services.ChatGui.Print(
            new SeStringBuilder()
                .AddText($"{task.Task.Name} ")
                .AddUiForeground($"+{amount}", GainColour)
                .AddText("  |  ")
                .AddUiForeground($"{task.Have:N0} / {task.Need:N0}", TotalColour)
                .AddText(task.Done ? "  |  done" : $"  |  {runs:N0} more like this")
                .Build(),
            "RelicRoute");
    }

    private void OnAether(int well, int amount)
    {
        if (well < 0 || well >= Aetherwells.Length)
            return;

        var phantom = this.data.Relics.First(r => r.Id == PhantomId);
        var key = Planner.CounterKey(phantom, 0, Aetherwells[well]);
        this.Progress.Counters[key] = Math.Min(AetherwellSize, this.Progress.Counters.GetValueOrDefault(key) + amount);
        this.Save();
    }
}
