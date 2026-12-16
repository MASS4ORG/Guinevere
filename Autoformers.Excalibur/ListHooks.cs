using System.Collections.Concurrent;
using System.Linq.Expressions;

namespace Autoformers;

/// <summary>
/// The owner methods a list names in <c>[ListDrawerSettings]</c> to tint its rows and to draw before and after each
/// row and in its title bar. Methods bind once per owner type; a name that does not bind is reported once per frame
/// and the hook is skipped. A shared list calls the methods on its first owner.
/// </summary>
sealed class ListHooks
{
    internal static readonly ListHooks None = new(null!, null!, null, null, null, null);

    readonly FormField _field;
    readonly ListDrawerSettingsAttribute _settings;
    readonly Func<object, int, Color, Color>? _color;
    readonly Action<object, Gui, int>? _begin;
    readonly Action<object, Gui, int>? _end;
    readonly Action<object, Gui>? _title;

    ListHooks(FormField field, ListDrawerSettingsAttribute settings, Func<object, int, Color, Color>? color,
        Action<object, Gui, int>? begin, Action<object, Gui, int>? end, Action<object, Gui>? title)
    {
        (_field, _settings, _color, _begin, _end, _title) = (field, settings, color, begin, end, title);
    }

    /// <summary>Whether an element hook draws around each row, which then needs a vertical block of its own.</summary>
    internal bool WrapsElements => _begin is not null || _end is not null;

    /// <summary>Whether the rows are tinted.</summary>
    internal bool TintsElements => _color is not null;

    /// <summary>
    /// Binds the hooks <paramref name="settings"/> names, once per frame so a bad name is reported once and both
    /// passes see the same hooks.
    /// </summary>
    internal static ListHooks For(FormField field, ListDrawerSettingsAttribute settings, string id,
        FormRenderContext context, Pass pass)
    {
        if (settings.ElementColor is null && settings.OnBeginListElementGUI is null
            && settings.OnEndListElementGUI is null && settings.OnTitleBarGUI is null)
        {
            return None;
        }

        return context.Presented($"{id}/hooks", pass, () => Bind(field, settings));
    }

    static ListHooks Bind(FormField field, ListDrawerSettingsAttribute settings)
    {
        var owner = field.Target.GetType();
        return new ListHooks(field, settings,
            Resolve(field, settings.ElementColor, ListHookResolver.ForColor(owner, settings.ElementColor)),
            Resolve(field, settings.OnBeginListElementGUI,
                ListHookResolver.ForElement(owner, settings.OnBeginListElementGUI)),
            Resolve(field, settings.OnEndListElementGUI,
                ListHookResolver.ForElement(owner, settings.OnEndListElementGUI)),
            Resolve(field, settings.OnTitleBarGUI, ListHookResolver.ForTitle(owner, settings.OnTitleBarGUI)));
    }

    static T? Resolve<T>(FormField field, string? name, ListHookResolver.Binding<T>? binding) where T : class
    {
        if (binding?.Failure is { } failure)
        {
            field.Options.Report(FormFailureKind.Presentation, field.Target, name!, failure);
        }

        return binding?.Method;
    }

    /// <summary>The tint of the row at <paramref name="index"/>, or null when untinted or the method failed.</summary>
    internal Color? ElementColor(Gui gui, int index)
    {
        if (_color is null)
        {
            return null;
        }

        var style = new FormStyle(gui);
        try
        {
            var tint = _color(_field.Target, index, style.Background);
            return tint.Equals(style.Background) ? null : tint;
        }
        catch (Exception exception)
        {
            _field.Options.Report(FormFailureKind.Presentation, _field.Target, _settings.ElementColor!, exception);
            return null;
        }
    }

    /// <summary>Runs the hook before the row at <paramref name="index"/>.</summary>
    internal void Begin(Gui gui, int index)
    {
        if (_begin is { } hook)
        {
            RunElement(gui, hook, _settings.OnBeginListElementGUI!, index);
        }
    }

    /// <summary>Runs the hook after the row at <paramref name="index"/>.</summary>
    internal void End(Gui gui, int index)
    {
        if (_end is { } hook)
        {
            RunElement(gui, hook, _settings.OnEndListElementGUI!, index);
        }
    }

    /// <summary>Runs the title-bar hook.</summary>
    internal void Title(Gui gui)
    {
        if (_title is null)
        {
            return;
        }

        try
        {
            _title(_field.Target, gui);
        }
        catch (Exception exception)
        {
            ReportDrawFailure(gui, _settings.OnTitleBarGUI!, exception);
        }
    }

    void RunElement(Gui gui, Action<object, Gui, int> hook, string name, int index)
    {
        try
        {
            hook(_field.Target, gui, index);
        }
        catch (Exception exception)
        {
            ReportDrawFailure(gui, name, exception);
        }
    }

    /// <summary>Reports a drawing hook that threw, in the build pass only so each frame reports it once.</summary>
    void ReportDrawFailure(Gui gui, string name, Exception exception)
    {
        if (gui.Pass == Pass.Pass1Build)
        {
            _field.Options.Report(FormFailureKind.Callback, _field.Target, name, exception);
        }
    }
}

/// <summary>Binds the owner methods behind <see cref="ListHooks"/> once per owner type.</summary>
static class ListHookResolver
{
    const BindingFlags Flags =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static readonly ConditionalWeakTable<Type, ConcurrentDictionary<(string Name, Type Kind), Lazy<object>>> Cache =
        new();

    /// <summary>A compiled hook, or the reason the name could not be bound.</summary>
    internal sealed record Binding<T>(T? Method, Exception? Failure) where T : class;

    /// <summary><c>Color M(int index)</c> or <c>Color M(int index, Color defaultColor)</c>, either color type.</summary>
    internal static Binding<Func<object, int, Color, Color>>? ForColor(Type owner, string? name) =>
        Bind(owner, name, "a Color method taking (int index) or (int index, Color defaultColor)", CompileColor);

    /// <summary><c>void M(int index)</c> or <c>void M(Gui gui, int index)</c>.</summary>
    internal static Binding<Action<object, Gui, int>>? ForElement(Type owner, string? name) =>
        Bind(owner, name, "a void method taking (int index) or (Gui gui, int index)", CompileElement);

    /// <summary><c>void M()</c> or <c>void M(Gui gui)</c>.</summary>
    internal static Binding<Action<object, Gui>>? ForTitle(Type owner, string? name) =>
        Bind(owner, name, "a void method taking () or (Gui gui)", CompileTitle);

    static Binding<T>? Bind<T>(Type owner, string? name, string expected, Func<Type, MethodInfo, T?> compile)
        where T : class
    {
        if (name is null)
        {
            return null;
        }

        var key = (name, typeof(T));
        return (Binding<T>)Cache.GetValue(owner, static _ => new ConcurrentDictionary<(string, Type), Lazy<object>>())
            .GetOrAdd(key, _ => new Lazy<object>(() =>
            {
                var compiled = owner.GetMethods(Flags).Where(method => method.Name == name
                        && !method.ContainsGenericParameters)
                    .Select(method => compile(owner, method)).Where(static result => result is not null).ToArray();
                return compiled is [var only]
                    ? new Binding<T>(only, null)
                    : new Binding<T>(null, new InvalidOperationException(
                        $"List hook '{name}' on '{owner}' must name exactly one method: {expected}."));
            })).Value;
    }

    static Func<object, int, Color, Color>? CompileColor(Type owner, MethodInfo method)
    {
        var parameters = method.GetParameters();
        if (parameters.Length is not (1 or 2) || parameters[0].ParameterType != typeof(int)
            || (parameters.Length == 2 && !IsColor(parameters[1].ParameterType)) || !IsColor(method.ReturnType))
        {
            return null;
        }

        var target = Expression.Parameter(typeof(object), "owner");
        var index = Expression.Parameter(typeof(int), "index");
        var fallback = Expression.Parameter(typeof(Color), "default");
        Expression[] arguments = parameters.Length == 1
            ? [index]
            : [index, parameters[1].ParameterType == typeof(Color) ? fallback : Expression.Call(ToDrawing, fallback)];
        Expression call = Expression.Call(Instance(method, target, owner), method, arguments);
        if (method.ReturnType != typeof(Color))
        {
            call = Expression.Call(FromDrawing, call);
        }

        return Expression.Lambda<Func<object, int, Color, Color>>(call, target, index, fallback).Compile();
    }

    static Action<object, Gui, int>? CompileElement(Type owner, MethodInfo method)
    {
        var parameters = method.GetParameters();
        var takesGui = parameters.Length == 2 && parameters[0].ParameterType == typeof(Gui);
        if (method.ReturnType != typeof(void) || !(parameters.Length == 1 || takesGui)
            || parameters[^1].ParameterType != typeof(int))
        {
            return null;
        }

        var target = Expression.Parameter(typeof(object), "owner");
        var gui = Expression.Parameter(typeof(Gui), "gui");
        var index = Expression.Parameter(typeof(int), "index");
        Expression[] arguments = takesGui ? [gui, index] : [index];
        return Expression.Lambda<Action<object, Gui, int>>(
            Expression.Call(Instance(method, target, owner), method, arguments), target, gui, index).Compile();
    }

    static Action<object, Gui>? CompileTitle(Type owner, MethodInfo method)
    {
        var parameters = method.GetParameters();
        var takesGui = parameters is [{ ParameterType: var type }] && type == typeof(Gui);
        if (method.ReturnType != typeof(void) || !(parameters.Length == 0 || takesGui))
        {
            return null;
        }

        var target = Expression.Parameter(typeof(object), "owner");
        var gui = Expression.Parameter(typeof(Gui), "gui");
        Expression[] arguments = takesGui ? [gui] : [];
        return Expression.Lambda<Action<object, Gui>>(
            Expression.Call(Instance(method, target, owner), method, arguments), target, gui).Compile();
    }

    static Expression? Instance(MethodInfo method, ParameterExpression target, Type owner) =>
        method.IsStatic ? null : Expression.Convert(target, owner);

    static bool IsColor(Type type) => type == typeof(Color) || type == typeof(System.Drawing.Color);

    static readonly MethodInfo ToDrawing = typeof(ListHookResolver).GetMethod(nameof(ToDrawingColor),
        BindingFlags.Static | BindingFlags.NonPublic)!;

    static readonly MethodInfo FromDrawing = typeof(ListHookResolver).GetMethod(nameof(FromDrawingColor),
        BindingFlags.Static | BindingFlags.NonPublic)!;

    static System.Drawing.Color ToDrawingColor(Color color) =>
        System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B);

    static Color FromDrawingColor(System.Drawing.Color color) => Color.FromArgb(color.A, color.R, color.G, color.B);
}
