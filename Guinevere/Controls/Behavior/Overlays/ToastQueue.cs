namespace Guinevere;

/// <summary>
/// One queued toast: the caller's payload plus when it appeared and when it expires on <see cref="Gui.Clock"/>.
/// </summary>
/// <typeparam name="T">The caller's description of what the toast shows.</typeparam>
/// <param name="payload">What the toast shows.</param>
/// <param name="spawnedAt">Clock seconds when the toast was queued.</param>
/// <param name="expiresAt">Clock seconds when the toast expires.</param>
public sealed class ToastEntry<T>(T payload, float spawnedAt, float expiresAt)
{
    /// <summary>What the toast shows.</summary>
    public T Payload { get; } = payload;

    /// <summary>Clock seconds when the toast was queued.</summary>
    public float SpawnedAt { get; } = spawnedAt;

    /// <summary>Clock seconds when the toast expires.</summary>
    public float ExpiresAt { get; } = expiresAt;

    /// <summary>
    /// The toast's opacity from 0 to 1 at <paramref name="now"/>: faded in after spawning and out before expiring.
    /// </summary>
    public float Opacity(float now, float fadeInSeconds, float fadeOutSeconds)
    {
        var opacity = 1f;
        var age = now - SpawnedAt;
        if (age < fadeInSeconds)
        {
            opacity = age / fadeInSeconds;
        }

        var remaining = ExpiresAt - now;
        if (remaining < fadeOutSeconds)
        {
            opacity = Math.Min(opacity, remaining / fadeOutSeconds);
        }

        return Math.Clamp(opacity, 0f, 1f);
    }

    /// <summary>Asks for frames while the toast fades, and for one when its fade-out starts.</summary>
    public void RequestFrames(Gui gui, float now, float fadeInSeconds, float fadeOutSeconds)
    {
        var remaining = ExpiresAt - now;
        if (now - SpawnedAt < fadeInSeconds || remaining < fadeOutSeconds)
        {
            gui.RequestFrame();
        }
        else
        {
            gui.RequestFrameIn(remaining - fadeOutSeconds);
        }
    }
}

/// <summary>
/// The queue and timing model of toast notifications: entries are queued with a duration, expire against
/// <see cref="Gui.Clock"/>, can be dismissed, and are snapshotted once per frame so both passes show the same set.
/// </summary>
/// <typeparam name="T">The caller's description of what a toast shows.</typeparam>
public sealed class ToastQueue<T>
{
    readonly List<ToastEntry<T>> _entries = [];
    readonly List<ToastEntry<T>> _visible = [];

    /// <summary>The number of queued toasts, including ones that have expired but not yet been pruned.</summary>
    public int Count => _entries.Count;

    /// <summary>The unexpired toasts captured by the last build-pass <see cref="Update"/>, oldest first.</summary>
    public IReadOnlyList<ToastEntry<T>> Visible => _visible;

    /// <summary>
    /// Queues a toast that lasts <paramref name="duration"/> seconds from now; every call adds an entry.
    /// </summary>
    public ToastEntry<T> Enqueue(Gui gui, T payload, float duration)
    {
        var now = gui.Clock.Elapsed;
        var entry = new ToastEntry<T>(payload, now, now + duration);
        _entries.Add(entry);
        return entry;
    }

    /// <summary>
    /// On the build pass, prunes expired toasts and captures the visible set; other passes keep the capture.
    /// </summary>
    public void Update(Gui gui)
    {
        if (gui.Pass != Pass.Pass1Build)
        {
            return;
        }

        var now = gui.Clock.Elapsed;
        _entries.RemoveAll(entry => entry.ExpiresAt <= now);
        _visible.Clear();
        _visible.AddRange(_entries);
    }

    /// <summary>Removes one toast immediately; returns whether it was queued.</summary>
    public bool Dismiss(ToastEntry<T> entry) => _entries.Remove(entry);

    /// <summary>Removes every queued toast.</summary>
    public void Clear() => _entries.Clear();
}
