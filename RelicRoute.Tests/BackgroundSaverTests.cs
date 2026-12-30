using RelicRoute.Core;
using Xunit;

namespace RelicRoute.Tests;

public class BackgroundSaverTests
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(50);

    private readonly TaskCompletionSource disk = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource started = new();
    private readonly List<string> written = [];
    private readonly List<Exception> errors = [];
    private string settings = string.Empty;

    [Fact]
    public void SaveDoesNotWaitForTheDisk()
    {
        var saver = this.Saver(this.WriteWhenDiskIsFree);

        this.Save(saver, "1");

        Assert.Empty(this.written);
        this.disk.SetResult();
        saver.Finish(Long, NotNeeded);
        Assert.Equal(["1"], this.written);
    }

    [Fact]
    public async Task SavesDuringAWriteMergeIntoTheNewest()
    {
        var saver = this.Saver(this.WriteWhenDiskIsFree);
        this.Save(saver, "1");
        await this.started.Task.WaitAsync(Long);

        for (var i = 2; i <= 100; i++)
            this.Save(saver, $"{i}");
        this.disk.SetResult();
        saver.Finish(Long, NotNeeded);

        Assert.Equal(["1", "100"], this.written);
    }

    [Fact]
    public void SettingsAreCopiedOnTheCallingThread()
    {
        var thread = 0;
        var saver = new BackgroundSaver(() => $"{thread = Environment.CurrentManagedThreadId}", _ => Task.CompletedTask, this.errors.Add);

        saver.Save();

        Assert.Equal(Environment.CurrentManagedThreadId, thread);
    }

    [Fact]
    public void AFailedWriteIsReportedAndLaterSavesStillWork()
    {
        var saver = this.Saver(text => text == "1" ? throw new IOException("disk full") : this.Write(text));

        this.Save(saver, "1");
        Assert.True(SpinWait.SpinUntil(() => this.errors.Count == 1, Long));
        this.Save(saver, "2");
        saver.Finish(Long, NotNeeded);

        Assert.IsType<IOException>(Assert.Single(this.errors));
        Assert.Equal(["2"], this.written);
    }

    [Fact]
    public void FinishSavesAgainWhenTheLastWriteFailed()
    {
        var saver = this.Saver(_ => throw new IOException("disk full"));
        this.Save(saver, "1");

        saver.Finish(Long, this.SaveNow);

        Assert.Equal(["1"], this.written);
    }

    [Fact]
    public async Task FinishDoesNotHangOnAStuckWrite()
    {
        var saver = this.Saver(this.WriteWhenDiskIsFree);
        this.Save(saver, "1");
        await this.started.Task.WaitAsync(Long);
        this.Save(saver, "2");

        saver.Finish(Short, this.SaveNow);

        Assert.Equal(["2"], this.written);
    }

    [Fact]
    public async Task AStuckWriteThatLandsLateDoesNotWin()
    {
        var saver = this.Saver(this.WriteWhenDiskIsFree);
        this.Save(saver, "1");
        await this.started.Task.WaitAsync(Long);
        this.Save(saver, "2");

        saver.Finish(TimeSpan.FromSeconds(1), () =>
        {
            this.SaveNow();
            this.disk.TrySetResult();
        });

        Assert.Equal(["2", "1", "2"], this.written);
    }

    [Fact]
    public void FinishWritesNothingWithoutASave() => this.Saver(this.Write).Finish(Long, NotNeeded);

    private static void NotNeeded() => Assert.Fail("The background write should have been enough.");

    private BackgroundSaver Saver(Func<string, Task> write) => new(() => this.settings, write, this.errors.Add);

    private void Save(BackgroundSaver saver, string text)
    {
        this.settings = text;
        saver.Save();
    }

    private void SaveNow() => this.written.Add(this.settings);

    private Task Write(string text)
    {
        this.written.Add(text);
        return Task.CompletedTask;
    }

    private async Task WriteWhenDiskIsFree(string text)
    {
        this.started.TrySetResult();
        await this.disk.Task;
        this.written.Add(text);
    }
}
