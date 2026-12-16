namespace Autoformers;

/// <summary>List rows: the label an element takes from one of its members.</summary>
static partial class FormGroups
{
    static void ApplyElementLabel(Gui gui, FormField collection, FormField entry, string memberName)
    {
        try
        {
            entry.Label = ElementLabel(entry.GetValue(), memberName);
        }
        catch (Exception exception)
        {
            if (gui.Pass == Pass.Pass1Build)
            {
                collection.Options.Report(FormFailureKind.Read, entry.GetValue() ?? collection.Target, memberName,
                    exception);
            }
        }
    }

    /// <summary>
    /// The text an element shows for its label member, read from a non-null element and never blank. The member is a
    /// field, a property or a parameterless method of the element, named with or without a leading <c>$</c>.
    /// </summary>
    internal static string ElementLabel(object? element, string memberName)
    {
        if (element is null)
        {
            throw new InvalidOperationException(
                $"List element label member '{memberName}' cannot be read from a null element.");
        }

        var name = memberName.StartsWith('$') ? memberName[1..] : memberName;
        var label = ReadLabelMember(ElementLabelMember(element.GetType(), name), element, name);
        return label?.ToString() is { Length: > 0 } text
            ? text
            : throw new InvalidOperationException($"List element label member '{memberName}' returned no text.");
    }

    static MemberInfo ElementLabelMember(Type type, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var members = type.GetMember(memberName, flags)
            .Where(static member => member is PropertyInfo or FieldInfo
                || member is MethodInfo { IsGenericMethodDefinition: false } method
                && method.GetParameters().Length == 0).ToArray();
        return members.Length == 1 ? members[0] : throw new MissingMemberException(type.FullName, memberName);
    }

    static object? ReadLabelMember(MemberInfo member, object element, string memberName) => member switch
    {
        PropertyInfo { GetMethod: not null } property when property.GetIndexParameters().Length == 0 =>
            property.GetValue(element),
        FieldInfo field => field.GetValue(element),
        MethodInfo method when method.ReturnType != typeof(void) => ReadLabelMethod(method, element),
        _ => throw new InvalidOperationException(
            $"List element label member '{memberName}' must be a readable, non-indexed property or field, "
            + "or a method returning a value.")
    };

    static object? ReadLabelMethod(MethodInfo method, object element)
    {
        try
        {
            return method.Invoke(element, null);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(exception.InnerException);
            throw;
        }
    }
}
