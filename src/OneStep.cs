// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// One step of this mod in the world. What holds for all of it is asked of Kiln once, however many of its jobs want to know (<see cref="Once{T}"/>, <see cref="Notes{T}"/>): who is there, and what the save
/// has of them. One such question is cheap. But every animal at home asked three of them in each step, and they were most of what the mounts at home took from everybody on the server (a lab, 31 December).
/// Between two steps, where a command or a key comes in, and on any other thread, everything is asked anew as before.
/// </summary>
internal static class OneStep
{
    [ThreadStatic] private static ulong t_now;
    private static ulong s_last;

    /// <summary>The number of the step that is under way on this thread. 0: none is.</summary>
    internal static ulong Now => t_now;

    /// <summary>The tick thread.</summary>
    internal static void Begins() => t_now = ++s_last;
    internal static void Ends() => t_now = 0;
}

/// <summary>An answer that holds for one step (<see cref="OneStep"/>).</summary>
/// <param name="asks">What it throws goes to whoever asked, and is asked again the next time.</param>
internal sealed class Once<T>(Func<T> asks)
{
    private ulong _at;
    private T? _has;

    internal T Now
    {
        get
        {
            var now = OneStep.Now;
            if (now == 0) return asks();
            if (_at != now) (_has, _at) = (asks(), now);
            return _has!;
        }
    }

    /// <summary>It may be another one from now on.</summary>
    internal void Forget() => (_has, _at) = (default, 0);
}

/// <summary>A creature of ours in the world. Whether its number still means the same one Kiln looks up among the players, then among the things, then among all that was spawned: ten times as long as the question
/// where it stands. Every order to it asks for that first, so it is asked once in a step (<see cref="OneStep"/>).</summary>
internal abstract class OurBody(EntityRef entity)
{
    private ulong _at;
    private bool _is;

    /// <summary>Not every body has its serial number in the step it is made in.</summary>
    internal EntityRef Ref => entity.HasSerial ? entity : entity = EntityRef.Of(entity.Id);

    internal bool IsAlive
    {
        get
        {
            var now = OneStep.Now;
            if (now == 0) return Ref.IsAlive;
            if (_at != now) (_is, _at) = (Ref.IsAlive, now);
            return _is;
        }
    }
}
