namespace MASS4.Attributes;

/// <summary>Places a member on a named tab. Members with the same tab-set name share a tab bar.</summary>
[PublicAPI]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method, AllowMultiple = true)]
public sealed class TabGroupAttribute : PropertyGroupAttribute
{
    /// <summary>Places a member in the default tab set, or in a set specified as <c>Set/Tab</c>.</summary>
    public TabGroupAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Contains('/') ? name : $"Default/{name}";
    }

    /// <summary>Places a member in a named tab set and tab.</summary>
    public TabGroupAttribute(string groupName, string tabName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupName);
        ArgumentException.ThrowIfNullOrWhiteSpace(tabName);
        Name = $"{groupName}/{tabName}";
    }

    /// <summary>The tab set and tab name, separated by a slash.</summary>
    public string Name { get; }
}
