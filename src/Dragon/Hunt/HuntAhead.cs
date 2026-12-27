// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace WarHorse;

/// <summary>The code of the fight is made ready while a trap stands, a little of it in each step. Otherwise whatever she does for the first time since the server started takes the step it happens in 5 to 20 ms longer.</summary>
internal static class HuntAhead
{
    /// <summary>Milliseconds of a step, and one method more.</summary>
    private const double Takes = 1;
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    private static readonly Type[] s_types =
    [
        typeof(HuntMind), typeof(HuntWay), typeof(HuntFloor), typeof(HuntGround), typeof(HuntHoles), typeof(HuntVaults), typeof(HuntLand), typeof(HuntFlat), typeof(HuntCurve), typeof(HuntStroke), typeof(HuntClips), typeof(HuntNumbers), typeof(HuntTrap),
        typeof(DragonFire), typeof(DragonPrey), typeof(DragonLooks), typeof(DragonClips), typeof(Hunts), typeof(LiveHunts), typeof(LiveDragons), typeof(WildDragons), typeof(TrapInTheWorld),
        typeof(LiveHuntGround), typeof(LiveOwnTrench), typeof(LiveOwnTrees), typeof(OwnAbout), typeof(OwnTrees),
    ];
    private static IEnumerator<MethodBase>? s_methods;

    /// <summary>So many are ready.</summary>
    internal static int Ready { get; private set; }
    internal static bool Done { get; private set; }
    /// <summary>The one that took longest, in milliseconds: for the log.</summary>
    internal static (string What, double Took) Slowest { get; private set; } = ("", 0);

    internal static void Step()
    {
        if (Done) return;
        s_methods ??= s_types.SelectMany(Of).GetEnumerator();
        for (var began = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(began).TotalMilliseconds < Takes;)
        {
            var one = Stopwatch.GetTimestamp();
            if (Done = !s_methods.MoveNext()) return;
            var found = Stopwatch.GetElapsedTime(one).TotalMilliseconds;
            try
            {
                RuntimeHelpers.PrepareMethod(s_methods.Current.MethodHandle);
                Ready++;
                if (Stopwatch.GetElapsedTime(one).TotalMilliseconds is var took && took > Slowest.Took) Slowest = ($"{s_methods.Current.DeclaringType?.Name}.{s_methods.Current.Name}, {found:0.0} of it to find it", took);
            }
            // Then it is made ready when it is called, like all the others.
            catch (Exception e) when (e is not OutOfMemoryException) { }
        }
    }

    private static IEnumerable<MethodBase> Of(Type type) => type.ContainsGenericParameters ? [] :
        type.GetMethods(All).Cast<MethodBase>().Concat(type.GetConstructors(All)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters && m.GetMethodBody() is not null).Concat(type.GetNestedTypes(All).SelectMany(Of));
}
