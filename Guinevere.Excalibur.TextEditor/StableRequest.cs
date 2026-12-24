namespace Guinevere;

/// <summary>What a provider request was asked about: a document version and two numbers such as a range or selection.</summary>
readonly record struct RequestKey(int Version, int A, int B);

/// <summary>
/// A provider request that starts once its key has stayed the same for a delay and publishes only a result still
/// asked for, so the caret resting or the text settling is what triggers it and moving on cancels it.
/// </summary>
sealed class StableRequest<TResult>
{
    readonly ProviderRequest<TResult> _request = new();
    RequestKey _observed = new(-1, -1, -1);
    RequestKey _requested = new(-1, -1, -1);
    double _since;

    /// <summary>Whether a request is running.</summary>
    internal bool IsPending => _request.IsPending;

    /// <summary>
    /// Notes the key at this time and returns whether a request for it should start now: the key has not been asked
    /// for yet and has held still for <paramref name="delay"/> seconds.
    /// </summary>
    internal bool Observe(RequestKey key, double now, double delay)
    {
        if (key != _observed)
        {
            _observed = key;
            _since = now;
        }

        return key != _requested && now - _since >= delay;
    }

    /// <summary>Cancels any running request and starts one for a key.</summary>
    internal void Start(RequestKey key, Func<CancellationToken, Task<TResult>> request)
    {
        _requested = key;
        _request.Start(request, key.Version);
    }

    /// <summary>Takes a finished result once; true only when it answers the current key.</summary>
    internal bool TryTake(RequestKey current, out TResult result) =>
        _request.TryTake(out result) && _requested == current;

    /// <summary>Whether a request for this key was started, whether it is still running or already answered.</summary>
    internal bool HasRequested(RequestKey key) => _requested == key;

    /// <summary>Whether frames are still needed: a request runs or the current key has not been asked for yet.</summary>
    internal bool IsWaiting(RequestKey current) => _request.IsPending || _requested != current;

    /// <summary>Cancels the running request and forgets what was asked, so the next key starts afresh.</summary>
    internal void Cancel()
    {
        AskAgain();
        _observed = _requested;
    }

    /// <summary>Cancels the running request and lets the same key be asked for again without a new delay.</summary>
    internal void AskAgain()
    {
        _request.Cancel();
        _requested = new RequestKey(-1, -1, -1);
    }
}
