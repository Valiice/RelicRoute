namespace RelicRoute.Core;

public sealed class BackgroundSaver(Func<string> serialize, Func<string, Task> write, Action<Exception> onError)
{
    private readonly Lock gate = new();
    private string? pending;
    private bool busy;
    private bool failed;
    private Task writing = Task.CompletedTask;

    public void Save()
    {
        lock (this.gate)
        {
            this.pending = serialize();
            if (this.busy)
                return;
            this.busy = true;
            this.writing = Task.Run(this.WritePending);
        }
    }

    public void Finish(TimeSpan patience, Action saveNow)
    {
        var finished = this.writing.Wait(patience);
        if (finished && !this.failed)
            return;

        lock (this.gate)
            this.pending = null;
        saveNow();

        // The write that was stuck holds older settings and may have landed after saveNow.
        if (!finished && this.writing.Wait(patience))
            saveNow();
    }

    private async Task WritePending()
    {
        while (this.TakePending() is { } text)
        {
            try
            {
                await write(text);
                this.failed = false;
            }
            catch (Exception e)
            {
                this.failed = true;
                onError(e);
            }
        }
    }

    private string? TakePending()
    {
        lock (this.gate)
        {
            var text = this.pending;
            this.pending = null;
            this.busy = text is not null;
            return text;
        }
    }
}
