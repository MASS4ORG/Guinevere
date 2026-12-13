using System.Collections.Specialized;
using System.ComponentModel;

namespace Guinevere;

/// <summary>Identifies a lifecycle notification from a <see cref="GuiModelScope"/>.</summary>
[PublicAPI]
public enum GuiModelScopeEventKind
{
    /// <summary>The scope has finished subscribing to its selected sources.</summary>
    Initialized,
    /// <summary>A selected model or collection reported an external change.</summary>
    StateUpdated,
    /// <summary>The scope released all of its event subscriptions.</summary>
    Disposed
}

/// <summary>Describes a lifecycle notification from a <see cref="GuiModelScope"/>.</summary>
[PublicAPI]
public sealed record GuiModelScopeEvent
{
    /// <summary>Creates a lifecycle notification with optional change source details.</summary>
    /// <param name="kind">The lifecycle stage.</param>
    /// <param name="source">The changed model or collection, when present.</param>
    /// <param name="propertyName">The changed model property, when present.</param>
    public GuiModelScopeEvent(GuiModelScopeEventKind kind, object? source = null, string? propertyName = null)
    {
        Kind = kind;
        Source = source;
        PropertyName = propertyName;
    }

    /// <summary>Gets the lifecycle stage.</summary>
    public GuiModelScopeEventKind Kind { get; }

    /// <summary>Gets the changed model or collection, when present.</summary>
    public object? Source { get; }

    /// <summary>Gets the changed model property, when present.</summary>
    public string? PropertyName { get; }
}

/// <summary>Owns model and collection change subscriptions for a headless GUI host.</summary>
/// <remarks>
/// The host supplies a redraw callback so this scope has no renderer or host reference. Dispose
/// the scope when the view is removed; this deterministically releases event handlers that would otherwise retain it.
/// </remarks>
[PublicAPI]
public sealed class GuiModelScope : IDisposable
{
    readonly Action _requestRedraw;
    readonly Action<GuiModelScopeEvent>? _lifecycle;
    readonly List<INotifyPropertyChanged> _models = [];
    readonly List<INotifyCollectionChanged> _collections = [];
    bool _disposed;

    /// <summary>Subscribes to selected observable models and collections, then reports initialization once.</summary>
    /// <param name="targets">Models and collections selected by the host.</param>
    /// <param name="requestRedraw">Host callback that schedules a GUI frame after an external change.</param>
    /// <param name="lifecycle">Optional callback for initialization, state updates, and disposal.</param>
    public GuiModelScope(
        IEnumerable<object> targets,
        Action requestRedraw,
        Action<GuiModelScopeEvent>? lifecycle = null)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(requestRedraw);
        _requestRedraw = requestRedraw;
        _lifecycle = lifecycle;

        try
        {
            foreach (var target in targets)
            {
                ArgumentNullException.ThrowIfNull(target);
                if (target is INotifyPropertyChanged model && target is not INotifyCollectionChanged
                    && !_models.Any(existing => ReferenceEquals(existing, model)))
                {
                    _models.Add(model);
                    model.PropertyChanged += OnPropertyChanged;
                }

                if (target is INotifyCollectionChanged collection
                    && !_collections.Any(existing => ReferenceEquals(existing, collection)))
                {
                    _collections.Add(collection);
                    collection.CollectionChanged += OnCollectionChanged;
                }
            }

            _lifecycle?.Invoke(new GuiModelScopeEvent(GuiModelScopeEventKind.Initialized));
        }
        catch
        {
            Unsubscribe();
            throw;
        }
    }

    /// <summary>Reports an external model change and asks the host to schedule a frame.</summary>
    /// <param name="source">The changed model or collection.</param>
    /// <param name="propertyName">The changed property name, when the source is a model.</param>
    public void NotifyStateUpdated(object? source = null, string? propertyName = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _lifecycle?.Invoke(new GuiModelScopeEvent(GuiModelScopeEventKind.StateUpdated, source, propertyName));
        _requestRedraw();
    }

    /// <summary>Releases every event subscription and reports disposal once.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unsubscribe();
        _lifecycle?.Invoke(new GuiModelScopeEvent(GuiModelScopeEventKind.Disposed));
    }

    void OnPropertyChanged(object? sender, PropertyChangedEventArgs args) => NotifyStateUpdated(sender, args.PropertyName);

    void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs args) => NotifyStateUpdated(sender);

    void Unsubscribe()
    {
        foreach (var model in _models)
        {
            model.PropertyChanged -= OnPropertyChanged;
        }

        foreach (var collection in _collections)
        {
            collection.CollectionChanged -= OnCollectionChanged;
        }

        _models.Clear();
        _collections.Clear();
    }
}
