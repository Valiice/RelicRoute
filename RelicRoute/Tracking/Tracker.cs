using Dalamud.Game.Chat;
using Dalamud.Game.DutyState;
using RelicRoute.Core;
using RelicRoute.Fates;
using RelicRoute.Game;

namespace RelicRoute.Tracking;

internal sealed class Tracker : IDisposable
{
    private const uint BonusAether = 11142;
    private const uint Aether = 11143;
    private const uint AetherwellFull = 11144;
    private const uint FirstAetherwell = 16551;
    private const int AetherwellSize = 10000;
    private static readonly string[] Aetherwells = ["green", "red", "blue", "yellow"];
    private static readonly TimeSpan WeaponUpdateDelay = TimeSpan.FromSeconds(1);

    private readonly RelicData data;
    private readonly Configuration config;
    private readonly FateWatch fates;
    private readonly Earnings earnings = new();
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

    public int Held { get; private set; } = -1;

    public Snapshot Snapshot { get; private set; } = new();

    public IReadOnlyList<StagePlan> Plans { get; private set; } = [];

    public ActiveBook? Book { get; private set; }

    public ActiveBook? PreviewBook { get; set; }

    public ActiveBook? OwnBook => this.Book is { } book && IsFor(book, this.Relic, this.Job) ? book : null;

    public IReadOnlyList<uint> MissingWeapons { get; private set; } = [];

    public bool NeedsEquip => this.MissingWeapons.Count > 0;

    public IReadOnlyList<uint> EquippableWeapons { get; private set; } = [];

    public IReadOnlyList<uint> CurrentWeapons => this.OwnBook is { Weapon: not 0 } book ? [book.Weapon]
        : this.Owned >= 0 ? this.Relic.Stages[this.Owned].Weapons[this.Job] : [];

    public SonarLink Sonar { get; } = new();

    public Pace Pace => this.Progress.Pace;

    public static int Today => DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;

    private static bool Ready => Services.PlayerState.IsLoaded;

    public bool OnJob => Services.PlayerState.ClassJob.RowId == this.Job;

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
        foreach (var key in Planner.CounterKeys(this.Relic, this.Job, task.Task))
            this.Progress.Counters[key] = Math.Clamp(value, 0, task.Task.Count);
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

        if (this.earnings.Record(this.Pace, Today))
            this.config.Save();
        this.PickDefaults();
        this.Book = this.PreviewBook ?? GameState.ReadBook(this.data.Books);
        this.TickFinishedBook();
        (this.Owned, this.Snapshot, this.Plans) = this.PlanFor(this.Relic, this.Job);
        this.Held = Planner.ReachedStage(this.Relic, this.Job, this.Snapshot);
        this.MissingWeapons = this.Plans.Count == 0 || this.Owned < 0 ? [] : Planner.MissingWeapons(this.Relic, this.Owned, this.Plans[0], this.CurrentWeapons, GameState.IsEquipped);
        this.EquippableWeapons = this.OnJob ? this.CurrentWeapons.Where(w => !GameState.IsEquipped(w) && GameState.FindWeapon(w) is not null).ToList() : [];
        this.TraceQuests();
        this.fates.Watch(this.NeededFates());
        this.Refreshed?.Invoke();
    }

    public void EquipWeapons() => WeaponSwap.Equip(this.EquippableWeapons, this.Job);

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

    private static bool IsFor(ActiveBook book, Relic relic, uint job) =>
        book.Weapon == 0 ? relic.Id == CounterReader.BookRelic : relic.Stages.Any(s => s.Weapons.GetValueOrDefault(job, []).Contains(book.Weapon));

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

        CounterReader.Read(relic, job, owned, snapshot, progress);
        if (owned >= 0 && owned + 1 < relic.Stages.Count && relic.Stages[owned + 1].Tasks.Any(t => t.Checks.Any(c => c.Book != 0)))
        {
            snapshot.BooksDone.UnionWith(GameState.BooksDone(relic.Stages[owned].Weapons[job]));
            snapshot.ActiveBook = this.Book is { } book && IsFor(book, relic, job) ? book.Book.Id : 0;
        }

        return (owned, snapshot, Planner.Plan(relic, job, owned, snapshot, this.config.Route, progress.Choices));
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
                if (active.Book.Fates[i].StartsAfter is { } first)
                    yield return first;
            }
        }

        foreach (var fate in this.Plans.Take(1).SelectMany(p => p.Tasks).Where(t => !t.Done).SelectMany(t => t.Source?.Fates ?? []))
            yield return fate;
    }

    private void OnLogin()
    {
        this.earnings.Forget();
        Services.Framework.RunOnTick(this.Refresh, TimeSpan.FromSeconds(5));
    }

    // Without this, clicks after logging out would be saved for nobody and the next character's tomestones would count as earned.
    private void OnLogout(int type, int code)
    {
        this.earnings.Forget();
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
        Services.ToastGui.ShowError($"Equip {ItemTable.Names(this.MissingWeapons)} before the last boss dies, or this run will not count.");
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
        var (relicId, stage) = CounterReader.StepOf(gain.Counter);
        var relic = this.data.Relics.First(r => r.Id == relicId);
        var job = Services.PlayerState.ClassJob.RowId;
        if (!relic.Stages[stage].Weapons.TryGetValue(job, out var weapons))
            return;

        if (gain.Counter == CounterReader.Density)
        {
            var key = Planner.CounterKey(relic, job, gain.Counter);
            this.Progress.Counters[key] = this.Progress.Counters.GetValueOrDefault(key) + gain.Amount;
            this.config.Save();
        }

        var task = this.PlanFor(relic, job).Plans.SelectMany(p => p.Tasks).FirstOrDefault(t => t.Task.Counter == gain.Counter);
        if (Diagnostics.Enabled)
            Diagnostics.Event($"{gain.Counter} +{gain.Amount}, weapon value {GameState.WeaponValue(weapons[0])}, glass {AnimaGlass.Density}, anima quest {GameState.AnimaQuestState()}, now {task?.Have} of {task?.Need}");
        if (task is not null)
            GainMessage.Print(task, gain.Amount);

        this.Refresh();
    }

    private void OnAether(int well, int amount)
    {
        if (well < 0 || well >= Aetherwells.Length)
            return;

        var phantom = this.data.Relics.First(r => r.Id == CounterReader.Phantom);
        var key = Planner.CounterKey(phantom, 0, Aetherwells[well]);
        this.Progress.Counters[key] = Math.Min(AetherwellSize, this.Progress.Counters.GetValueOrDefault(key) + amount);
        this.Save();
    }
}
