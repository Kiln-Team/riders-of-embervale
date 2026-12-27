// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One stride as it lies on the ground.</summary>
/// <param name="Numbers">What its effect is told (shaders/tracks.hlsl): how much higher than its plane the ground lies under each of the four prints, how fresh it is, and a number of its own.</param>
internal readonly record struct Stride(WorldPosition At, Quaternion Turn, float[] Numbers);

/// <summary>Why a stride of a line isn't there.</summary>
internal enum LeftOut { NoGround, Water, Steep, Unloaded }

// The ground under a line of tracks. It is looked at a few strides in each step, from the end by the spot outwards: Kiln answers only so many questions to it in one, for all mods together. What it has said of a stride
// stays known, so one that takes seven looks is done even where every step has time for one.
internal sealed partial class Prowler
{
    /// <summary>Metres a stride lies over the ground, or the snow would swallow it: the ground a player sees is not quite the one the game walks on. The effect draws it a little nearer to the eye as well.</summary>
    private const double LiesOver = 0.04;
    /// <summary>How far off its middle the slope is measured, and how steep it can be: rise over run. No animal walks up more.</summary>
    private const double SlopeOver = 0.6, Steepest = 1.2;
    /// <summary>So much higher or lower than the last stride the next one can lie, over a cliff.</summary>
    internal const double Highest = 70;
    /// <summary>Seconds until a stride is asked about again whose ground wasn't loaded.</summary>
    private const double AsksAgain = 1;

    /// <summary>To the right and ahead of its middle: two for the slope, then the four prints in the order in which the shader has them.</summary>
    private static readonly (double Right, double Ahead)[] s_around = [(0, SlopeOver), (SlopeOver, 0), (0.17, 0.20), (0.20, 0.56), (-0.17, -0.60), (-0.20, -0.24)];

    /// <summary>The ground under the line as far as it has been looked at, from the end by the spot outwards.</summary>
    internal readonly List<Stride?> Ground = [];
    /// <summary>How high the ground is where the search begins.</summary>
    internal double Height;
    /// <summary>Steps in which nobody could say how the ground lies under the stride it is at.</summary>
    internal int Asked;
    private WorldPosition? _middle;
    private readonly double[] _around = new double[s_around.Length];
    private int _known;
    private readonly int[] _out = new int[Enum.GetValues<LeftOut>().Length];
    /// <summary>Those whose ground wasn't loaded.</summary>
    private readonly Queue<int> _again = new();
    private double _asksIn;

    internal bool Whole => Line.Count > 0 && Ground.Count >= Line.Count;
    internal int Laid => Ground.Count(stride => stride is not null);
    internal int Out(LeftOut why) => _out[(int)why];

    /// <summary>Another line: nothing is known of its ground.</summary>
    internal void Takes(int day, IReadOnlyList<Print> line, double height)
    {
        Wipes();
        Ground.Clear();
        _again.Clear();
        Array.Clear(_out);
        (Day, Line, Height, Told, Showed) = (day, line, height, false, false);
        Next();
    }

    /// <summary>Looks at the ground under the next strides.</summary>
    /// <param name="patience">Steps after which a stride whose ground nobody can say anything about is left out, for now.</param>
    internal void Walks(IWildHost host, WildLife life, int strides, int patience, double seconds)
    {
        for (; strides > 0 && Ground.Count < Line.Count; strides--)
        {
            if (LooksAt(host, life, Ground.Count, patience) is not { } done) return;
            if (done.Why is LeftOut.Unloaded) _again.Enqueue(Ground.Count);
            if (done.Why is { } why) _out[(int)why]++;
            Ground.Add(done.Stride);
        }
        // The land was still loading as somebody came near: such a stride isn't left out for the whole day.
        if (!Whole || _again.Count == 0 || (_asksIn -= seconds) > 0) return;
        if (LooksAt(host, life, _again.Peek(), 2) is not { } now) return;
        _asksIn = AsksAgain;
        var index = _again.Dequeue();
        if (now.Why is LeftOut.Unloaded)
        {
            _again.Enqueue(index);
            return;
        }
        _out[(int)LeftOut.Unloaded]--;
        if (now.Why is { } reason) _out[(int)reason]++;
        Ground[index] = now.Stride;
    }

    /// <summary>The highest ground there that lies up to so many metres higher or lower than a height. In short looks: what is far above or below is often not loaded, and an answer from there never comes.</summary>
    internal static (Probe Found, WorldPosition At, bool Earth) Top(IWildHost host, Flat at, double height, double rise, WildLife life)
    {
        var over = WildNumbers.SkyOver;
        var look = host.Top(at, height + over, WildNumbers.SkyDown, life);
        if (look.Found != Probe.No || rise <= over) return look;
        // It began inside the rock: there the ground is higher. Else there was none so far down.
        return look.At.Y >= height + over - 0.01 ? host.Top(at, height + rise, rise - over, life) : host.Top(at, height - over + 1, rise - over + 1, life);
    }

    private void Next() => (_middle, _known, Asked) = (null, 0, 0);

    /// <summary>The last height that is known before this one.</summary>
    private double Before(int index)
    {
        for (var i = Math.Min(index, Ground.Count) - 1; i >= 0; i--)
            if (Ground[i] is { } stride) return stride.At.Y - LiesOver;
        return Height;
    }

    /// <summary>Null: not in this step. Else the stride, or why there is none.</summary>
    private (Stride? Stride, LeftOut? Why)? LooksAt(IWildHost host, WildLife life, int index, int patience)
    {
        var of = Line.Count - 1 - index;
        var print = Line[of];
        if (_middle is not { } middle)
        {
            var from = Before(index);
            var (found, at) = host.Awaits(new(print.At.X, from + WildNumbers.StepUp, print.At.Z), 2 * WildNumbers.StepUp);
            // More than that from one stride to the next: from higher up. And over a cliff, or past a stretch that nothing is known of, from the sky.
            if (found == Probe.No) (found, at) = host.Awaits(new(print.At.X, from + 4 * WildNumbers.StepUp, print.At.Z), 8 * WildNumbers.StepUp);
            if (found == Probe.No) (found, at, _) = Top(host, print.At, from, Highest, life);
            if (found == Probe.Later && ++Asked < patience) return null;
            if (found != Probe.Yes) return None(found == Probe.Later ? LeftOut.Unloaded : LeftOut.NoGround);
            if (host.Water(at)) return None(LeftOut.Water);
            _middle = middle = at;
        }
        for (; _known < s_around.Length; _known++)
        {
            var (right, ahead) = s_around[_known];
            var place = Flat.Of(middle).Along(print.Yaw, ahead).Along(print.Yaw + 90, right);
            var (found, ground) = host.Awaits(new(place.X, middle.Y + 1, place.Z), 2);
            if (found == Probe.Later && ++Asked < patience) return null;
            _around[_known] = found == Probe.Yes ? ground.Y - middle.Y : double.NaN;
        }
        double Rise(int look) => double.IsNaN(_around[look]) ? 0 : _around[look] / SlopeOver;
        var (up, aside) = (Rise(0), Rise(1));
        if (Math.Sqrt(up * up + aside * aside) > Steepest) return None(LeftOut.Steep);
        var numbers = new float[6];
        for (var i = 0; i < 4; i++)
        {
            var (right, ahead) = s_around[i + 2];
            if (!double.IsNaN(_around[i + 2])) numbers[i] = (float)Math.Clamp(_around[i + 2] - ahead * up - right * aside, -0.4, 0.4);
        }
        numbers[4] = Line.Count > 1 ? (float)of / (Line.Count - 1) : 1;
        numbers[5] = (float)(of * 0.6180339887 % 1);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(print.Yaw * Math.PI / 180))
            * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)-Math.Atan(up))
            * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Math.Atan(aside));
        Next();
        return (new Stride(middle with { Y = middle.Y + LiesOver }, turn, numbers), null);

        (Stride?, LeftOut?)? None(LeftOut why)
        {
            Next();
            return (null, why);
        }
    }

    /// <summary>Whether whoever follows the line comes into the shroud, at its end or halfway. Later: the ground there hasn't been looked at, or the game is still loading its shroud.</summary>
    internal Probe Shrouded(IWildHost host)
    {
        foreach (var index in (ReadOnlySpan<int>)[0, Line.Count - 1 - Line.Count / 2])
        {
            if (Ground.Count <= index) return Probe.Later;
            var at = Line[Line.Count - 1 - index].At;
            if (host.Shroud(new(at.X, Ground[index]?.At.Y ?? Before(index), at.Z)) is not Probe.No and var shroud) return shroud;
        }
        return Probe.No;
    }

    /// <summary>What became of the line, for the log.</summary>
    internal string Says()
    {
        List<string> why = [];
        void Add(LeftOut what, string words)
        {
            if (Out(what) > 0) why.Add(string.Create(CultureInfo.InvariantCulture, $"{Out(what)} {words}"));
        }
        Add(LeftOut.NoGround, "without ground");
        Add(LeftOut.Water, "in water or tar");
        Add(LeftOut.Steep, "too steep");
        Add(LeftOut.Unloaded, "where the land isn't loaded yet");
        if (Ground.Count < Line.Count) why.Add($"{Line.Count - Ground.Count} not looked at");
        var reasons = why.Count == 0 ? "" : $" ({string.Join(", ", why)})";
        if (Laid == 0) return $"none of its {Line.Count} strides could be laid{reasons}";
        var (first, last) = (Ground.FindLast(stride => stride is not null)!.Value.At, Ground.Find(stride => stride is not null)!.Value.At);
        return $"{Laid} of {Line.Count} strides lie on the ground{reasons}, from {At(first)} to {At(last)}";
    }

    private static string At(WorldPosition at) => string.Create(CultureInfo.InvariantCulture, $"({at.X:0.0}, {at.Y:0.0}, {at.Z:0.0})");
}
