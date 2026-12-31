// SPDX-License-Identifier: MIT
using System.Linq.Expressions;
using System.Reflection;
using Kiln;

namespace WarHorseLab;

/// <summary>War Horse's own types, by reflection: a mod shares none with another, and the shipped mod gets no door for a lab.</summary>
internal static class Reach
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>A command's reply is cut at about a thousand characters: a long answer goes out in pieces, and the driver puts them together.</summary>
    internal static void Say(CommandContext c, System.Text.Json.Nodes.JsonNode answer)
    {
        foreach (var piece in answer.ToJsonString().Chunk(800)) c.Reply(new string(piece));
    }

    /// <summary>Which War Horse to ask. After a reload the server still has the old one in memory; the newest is the one that runs.</summary>
    internal static Func<Assembly?> Find { get; set; } =
        static () => AppDomain.CurrentDomain.GetAssemblies().LastOrDefault(a => a.GetName().Name == "WarHorse");

    private static Assembly Mod => Find() ?? throw new CommandException("War Horse is not loaded");

    internal static Type Type(string name) => Mod.GetType("WarHorse." + name) ?? throw new CommandException($"War Horse has no type {name} any more");

    internal static object New(string type, params object?[] args) => Activator.CreateInstance(Type(type), Any & ~BindingFlags.Static, null, args, null)!;

    internal static object? Call(object on, string method, params object?[] args)
    {
        var type = on as Type ?? on.GetType();
        var found = type.GetMethods(Any).FirstOrDefault(m => m.Name == method && m.GetParameters() is var all && all.Length >= args.Length && all.Skip(args.Length).All(p => p.IsOptional))
            ?? throw new CommandException($"{type.Name} has no {method} with {args.Length} arguments any more");
        object?[] given = [.. args, .. found.GetParameters().Skip(args.Length).Select(p => p.DefaultValue)];
        try { return AsWarHorse(() => found.Invoke(on is Type ? null : on, given)); }
        catch (TargetInvocationException e) when (e.InnerException is { } inner) { throw new CommandException($"{type.Name}.{method}: {inner.Message}"); }
    }

    /// <summary>Kiln gives every mod its own data and goes by which mod runs. Asked in the lab's name, War Horse would look into the lab's
    /// empty notes. This is what Kiln itself does around a mod's event handler, and what comes after an await stays War Horse's too.</summary>
    private static object? AsWarHorse(Func<object?> act)
    {
        var kiln = typeof(ModContext).Assembly;
        if (typeof(ModContext).GetMethod("OwnerOfAssembly", Any)!.Invoke(null, [Mod]) is not { } owner) return act();
        var before = kiln.GetType("Kiln.ModAttribution")!.GetMethod("Capture", Any)!.Invoke(null, null)!;
        before.GetType().GetMethod("SwitchToScheduled", Any)!.Invoke(before, [owner]);
        try { return act(); }
        finally { before.GetType().GetMethod("Restore", Any)!.Invoke(before, null); }
    }

    /// <summary>What the horse's own description says, for the questions that ask how an animal lives.</summary>
    internal static object Horse => Get(Type("Mounts"), "Default")!;

    /// <summary>The coat determines which mod cooked the model. The name alone assumes the main mod.</summary>
    internal static (string Name, Guid Id) Look(object looks, string? coat, string? armor) =>
        ((string)Call(looks, "NameOf", coat, armor)!, (Guid)Call(looks, "IdOf", coat, armor)!);

    /// <summary>A property or a field, also a captured constructor parameter ("&lt;host&gt;P").</summary>
    internal static object? Get(object on, string name)
    {
        var type = on as Type ?? on.GetType();
        var target = on is Type ? null : on;
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.GetProperty(name, Any) is { } p) return p.GetValue(target);
            if ((t.GetField(name, Any) ?? t.GetField($"<{name}>P", Any)) is { } f) return f.GetValue(target);
        }
        throw new CommandException($"{type.Name} has no {name} any more");
    }

    /// <summary>Sets a property from its text: on or off, a number, or the name of a choice.</summary>
    internal static object? Set(object on, string name, string value)
    {
        var rule = on.GetType().GetProperty(name, Any) is { CanWrite: true } p ? p : throw new CommandException($"{on.GetType().Name} has no {name} to set");
        rule.SetValue(on, rule.PropertyType.IsEnum ? Enum.Parse(rule.PropertyType, value, true) : Convert.ChangeType(value, rule.PropertyType, System.Globalization.CultureInfo.InvariantCulture));
        return rule.GetValue(on);
    }

    /// <summary>A Task of one of War Horse's own types, awaited; its result.</summary>
    internal static async Task<object?> Await(object? task)
    {
        await (Task)task!;
        return Get(task!, "Result");
    }

    /// <summary>Hears every event of HorseEvents, whatever its arguments are.</summary>
    internal static void ListenToAll(Action<string, object?[]> heard)
    {
        foreach (var e in Type("HorseEvents").GetEvents(Any))
        {
            var parameters = e.EventHandlerType!.GetMethod("Invoke")!.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
            var all = Expression.NewArrayInit(typeof(object), parameters.Select(p => Expression.Convert(p, typeof(object))));
            var body = Expression.Invoke(Expression.Constant(heard), Expression.Constant(e.Name), all);
            e.GetAddMethod(true)!.Invoke(null, [Expression.Lambda(e.EventHandlerType!, body, parameters).Compile()]);
        }
    }
}
