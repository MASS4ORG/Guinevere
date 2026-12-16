using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Guinevere.Tests;

public sealed class GuiModelScopeTests
{
    [Fact]
    public void SubscribesToEveryDistinctModelAndDisposesOnce()
    {
        var first = new TestModel();
        var second = new TestModel();
        var events = new List<GuiModelScopeEvent>();
        var redraws = 0;
        using var scope = new GuiModelScope([first, second, first], () => redraws++, events.Add);

        first.Name = "one";
        second.Name = "two";
        scope.Dispose();
        scope.Dispose();
        first.Name = "after";
        second.Name = "after";

        Assert.Equal(2, redraws);
        Assert.Equal(
            [GuiModelScopeEventKind.Initialized, GuiModelScopeEventKind.StateUpdated,
                GuiModelScopeEventKind.StateUpdated, GuiModelScopeEventKind.Disposed],
            events.Select(static item => item.Kind));
        Assert.Equal(nameof(TestModel.Name), events[1].PropertyName);
        Assert.Same(first, events[1].Source);
    }

    [Fact]
    public void SubscribesToObservableCollections()
    {
        var collection = new ObservableCollection<int>();
        var redraws = 0;
        var events = new List<GuiModelScopeEvent>();
        using var scope = new GuiModelScope([collection], () => redraws++, events.Add);

        collection.Add(1);
        scope.Dispose();
        collection.Add(2);

        Assert.Equal(3, redraws);
        Assert.Equal(GuiModelScopeEventKind.StateUpdated, events[1].Kind);
        Assert.Same(collection, events[1].Source);
    }

    [Fact]
    public void ObservesOtherPropertyChangesOnObservableCollections()
    {
        var collection = new NamedCollection();
        var redraws = 0;
        using var scope = new GuiModelScope([collection], () => redraws++);

        collection.Rename();
        Assert.Equal(1, redraws);
        scope.Dispose();
        collection.Rename();
        Assert.Equal(1, redraws);
    }

    [Fact]
    public void ObservesCollectionPropertyChangesWithoutCollectionChangeEvents()
    {
        var collection = new NamedCollection();
        var redraws = 0;
        using var scope = new GuiModelScope([collection], () => redraws++);

        collection.NotifyCountChanged();
        Assert.Equal(1, redraws);
    }

    [Fact]
    public void ManualStateUpdateUsesSameHostAndLifecycleCallbacks()
    {
        var model = new TestModel();
        var events = new List<GuiModelScopeEvent>();
        var redraws = 0;
        using var scope = new GuiModelScope([model], () => redraws++, events.Add);

        scope.NotifyStateUpdated(model, "External");

        Assert.Equal(1, redraws);
        Assert.Equal("External", events[1].PropertyName);
        Assert.Same(model, events[1].Source);
    }

    [Fact]
    public void RejectsNotificationsAfterDisposalAndValidatesCallbacks()
    {
        Assert.Throws<ArgumentNullException>(() => new GuiModelScope([], null!));
        using var scope = new GuiModelScope([], static () => { });

        scope.Dispose();

        Assert.Throws<ObjectDisposedException>(() => scope.NotifyStateUpdated());
    }

    [Fact]
    public void UsesReferenceIdentityAndUnsubscribesWhenInitializationCallbackFails()
    {
        var first = new EqualModel();
        var second = new EqualModel();
        var redraws = 0;
        using (var scope = new GuiModelScope([first, first, second], () => redraws++))
        {
            first.Raise();
            second.Raise();
            Assert.Equal(2, redraws);
        }

        first.Raise();
        second.Raise();
        Assert.Equal(2, redraws);

        Assert.Throws<InvalidOperationException>(() => new GuiModelScope([first], () => redraws++,
            _ => throw new InvalidOperationException("initialization failed")));
        first.Raise();
        Assert.Equal(2, redraws);
    }

    sealed class TestModel : INotifyPropertyChanged
    {
        string _name = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }
    }

    sealed class NamedCollection : ObservableCollection<int>
    {
        public void Rename() => OnPropertyChanged(new PropertyChangedEventArgs("Name"));
        public void NotifyCountChanged() => OnPropertyChanged(new PropertyChangedEventArgs("Count"));
    }

    sealed class EqualModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Raise)));

        public override bool Equals(object? obj) => obj is EqualModel;

        public override int GetHashCode() => 0;
    }
}
