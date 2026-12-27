// SPDX-License-Identifier: MIT
// What whoever stands at a harpoon sees of it on their screen: in the middle whether she is near enough and would be hit, how far she is, where to aim; and after a shot what has become of it.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What of it is on the screen, going in and out softly.</summary>
internal sealed class HarpoonModel
{
    private const double ComesIn = 0.2, Turns = 0.12, Settles = 0.1;
    /// <summary>What has become of a shot is there so long, and comes and goes in so many seconds.</summary>
    internal const double WordStays = 1.8, WordComes = 0.08, WordGoes = 0.35;

    /// <summary>0 to 1 each: that they stand there; that a bolt lies in it; that she is drawn, that she is near enough and that a shot now would hold her; and the words over the free ones.</summary>
    internal double Alpha { get; private set; }
    internal double Loaded { get; private set; }
    internal double Known { get; private set; }
    internal double Near { get; private set; }
    internal double Holds { get; private set; }
    internal double Signs { get; private set; }
    /// <summary>How far it is wound.</summary>
    internal double Wound { get; private set; }
    /// <summary>How far she is (<see cref="HarpoonLead.Metres"/>).</summary>
    internal double Metres { get; private set; }
    /// <summary>Where a bolt would hold: where that was last while it goes out.</summary>
    internal WorldPosition On { get; private set; }

    /// <summary>What has become of the last shot, and for how long that has been known.</summary>
    internal (HarpoonCame Came, double Metres)? Word { get; private set; }
    private double _wordFor;
    internal double WordAlpha => Word is null ? 0 : Math.Min(Share(_wordFor / WordComes), Share((WordStays - _wordFor) / WordGoes));

    /// <param name="own">Null: they don't stand at one.</param>
    /// <param name="does">Seconds it has done what it does.</param>
    /// <param name="waits">A shot of theirs is on its way that the server doesn't know of yet.</param>
    /// <param name="lead">Null: she isn't drawn here.</param>
    internal void Step(HarpoonView? own, double does, bool waits, HarpoonLead? lead, WorldPosition? on, bool signs, double seconds)
    {
        double To(double was, bool there, double takes) => Math.Clamp(was + (there ? 1 : -1) * seconds / takes, 0, 1);
        Alpha = To(Alpha, own is not null, ComesIn);
        Loaded = To(Loaded, own is { Does: ThrowerDoes.Loaded } && !waits, Turns);
        Signs = To(Signs, signs, ComesIn);
        // What has flown up to now has its own say.
        if (own is not null && lead is { } to && double.IsFinite(to.Metres))
        {
            var near = to.Reach != HarpoonReach.TooFar;
            // Never ease across the range limit or leave a gold sight on a shot that would miss.
            Metres = Known <= 0 || near != (Near > 0) ? to.Metres : double.Lerp(Metres, to.Metres, 1 - Math.Exp(-seconds / Settles));
            Near = near ? 1 : 0;
            Holds = to.Reach == HarpoonReach.Holds && own.Value.Does == ThrowerDoes.Loaded && !waits ? To(Holds, true, Turns) : 0;
        }
        else Holds = 0;
        Known = To(Known, own is not null && lead is not null, Turns);
        if (own is { } view)
            Wound = view.Does switch
            {
                ThrowerDoes.Winds => Share(does / ChainNumbers.Winds),
                ThrowerDoes.Rewinds => Share(does / (ChainNumbers.Rewinds - ChainNumbers.Shoots)),
                ThrowerDoes.Loaded when !waits => 1,
                _ => 0,
            };
        if (on is { } at) On = at;
        if (Word is not null && (_wordFor += seconds) >= WordStays) Word = null;
    }

    internal void Says(HarpoonCame came, double metres) => (Word, _wordFor) = ((came, metres), 0);

    private static double Share(double of) => Math.Clamp(of, 0, 1);
}

internal sealed class HarpoonPainter(Func<string, object?[], string> text)
{
    /// <summary>Under the middle, in units: the bar while it is wound, how far she is, and what has become of a shot. And the lines with the keys, from the lower edge.</summary>
    internal const float BarWide = 74, BarHigh = 5, BarBelow = 30, MetresBelow = 42, WordBelow = 78, KeysFromBottom = 196;
    private const float MetresHigh = 18, WarningHigh = 24, WordHigh = 27;
    /// <summary>The ring is so wide round the place to aim at, in metres where she is: whoever has the middle inside of it hits her. In units it is never smaller or larger than this.</summary>
    internal const float RingWide = 2, RingLeast = 20, RingMost = 70;
    private static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Pale = Color.FromRgba(0xa8a298_ff), Groove = Color.FromRgba(0x14130f_cc), Gold = Color.FromRgba(0xffc94a_ff), Hot = Color.FromRgba(0xffb45a_ff), Sorry = Color.FromRgba(0xffa88c_ff);

    /// <summary>
    /// The middle, for that is where they look. Out of reach: a small grey dot, and it says so. In reach: four lines round the dot. And one that would hold her now: all of it golden, thick and close together.
    /// </summary>
    internal void Middle(IWildPen pen, HarpoonModel m, float x, float y)
    {
        var (near, holds) = ((float)(m.Near * m.Known * m.Loaded), (float)(m.Holds * m.Known * m.Loaded));
        var ink = HorseHudColors.Mix(HorseHudColors.Mix(Pale, Ink, near), Gold, holds);
        var dot = 5.5f + 2.5f * holds;
        Mark(pen, x - dot / 2, y - dot / 2, dot, dot, ink, m.Alpha * (0.65 + 0.35 * near));
        var (gap, far, thick) = (14 - 5 * holds, 10 + 4 * holds, 2.6f + 1.9f * holds);
        if (near > 0)
            foreach (var side in (ReadOnlySpan<int>)[-1, 1])
            {
                Mark(pen, side < 0 ? x - gap - far : x + gap, y - thick / 2, far, thick, ink, m.Alpha * near);
                Mark(pen, x - thick / 2, side < 0 ? y - gap - far : y + gap, thick, far, ink, m.Alpha * near);
            }
        if (m.Wound is > 0 and < 1)
        {
            Box bar = new(x - BarWide / 2, y + BarBelow, BarWide, BarHigh);
            pen.Alpha = m.Alpha * 0.8;
            pen.Fill(new(bar.X - 1.5f, bar.Y - 1.5f, bar.Width + 3, bar.Height + 3), Groove, bar.Height / 2 + 1.5f);
            pen.Alpha = m.Alpha;
            pen.Fill(bar with { Width = Math.Max(BarHigh, BarWide * (float)m.Wound) }, Hot, BarHigh / 2);
        }
        if (m.Known <= 0) return;
        pen.Alpha = m.Alpha * m.Known;
        var metres = HarpoonShot.Metres(m.Metres);
        if (m.Near < 0.5)
        {
            // Keep the warning readable against both the sky and the fire, even while winding.
            var warning = text("harpoon/out-of-reach", [metres]);
            var width = pen.WidthOf(warning, WarningHigh, true);
            pen.Torn(new(x - width / 2 - 12, y + MetresBelow - 3, width + 24, 35));
            pen.Say(warning, x - width / 2, y + MetresBelow, WarningHigh, true, Sorry);
        }
        else Says(pen, metres + " m", x, y + MetresBelow, MetresHigh, HorseHudColors.Mix(Ink, Gold, holds));
    }

    /// <summary>With a dark edge round it: it has to be seen before the sky, before her and before her fire.</summary>
    private static void Mark(IWildPen pen, float x, float y, float wide, float high, Color ink, double alpha)
    {
        const float edge = 1.5f;
        pen.Alpha = alpha * 0.8;
        pen.Fill(new(x - edge, y - edge, wide + 2 * edge, high + 2 * edge), Groove, MathF.Min(wide, high) / 2 + edge);
        pen.Alpha = alpha;
        pen.Fill(new(x, y, wide, high), ink, MathF.Min(wide, high) / 2);
    }

    private static void Says(IWildPen pen, string words, float x, float y, float size, Color ink) => pen.Say(words, x - pen.WidthOf(words, size, true) / 2, y, size, true, ink);

    /// <summary>Where to aim: a ring where she will be as the bolt gets there, and a line of dots to it from where she is. Outside of the picture an arrow says to which side.</summary>
    /// <param name="ring">The middle of the ring, and whether it is in the picture.</param>
    /// <param name="her">Where she is now. Null: not in the picture.</param>
    /// <param name="wide">Of the ring from its middle, in units (<see cref="Ring"/>).</param>
    internal void Lead(IWildPen pen, HarpoonModel m, (Vector2 At, bool Inside) ring, Vector2? her, float wide, float middle)
    {
        // Out of reach it is there too, but faint: they may follow her with it until she comes near enough.
        var (near, holds) = (m.Near, (float)(m.Holds * m.Loaded));
        var alpha = m.Alpha * m.Known * (0.3 + 0.7 * near) * (0.55 + 0.45 * m.Loaded);
        var ink = HorseHudColors.Mix(HorseHudColors.Mix(Pale, Ink, (float)near), Gold, holds);
        if (!ring.Inside)
        {
            const float arrow = 40;
            var off = ring.At - new Vector2(middle, 540);
            pen.Alpha = m.Alpha * m.Known * 0.9;
            pen.Picture(WildHudPainter.ArrowOf(Math.Abs(off.X) >= Math.Abs(off.Y) ? off.X < 0 ? LeanSign.Left : LeanSign.Right : off.Y < 0 ? LeanSign.Forward : LeanSign.Back), new(ring.At.X - arrow / 2, ring.At.Y - arrow / 2, arrow, arrow), ink);
            return;
        }
        const int dots = 20;
        var one = 3.4f + 1.4f * holds;
        for (var i = 0; i < dots; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / dots);
            Mark(pen, ring.At.X + sin * wide - one / 2, ring.At.Y - cos * wide - one / 2, one, one, ink, alpha);
        }
        if (her is not { } from) return;
        var way = ring.At - from;
        var far = way.Length() - wide;
        if (far < 14) return;
        way /= way.Length();
        for (var on = far - 7; on > 4; on -= 15) Mark(pen, from.X + way.X * on - 1.5f, from.Y + way.Y * on - 1.5f, 3, 3, ink, alpha * 0.7);
    }

    /// <summary>So wide the ring is in the picture, in units.</summary>
    internal static float Ring(double metres, double degrees) => (float)Math.Clamp(RingWide * 540 / Math.Tan(degrees * Math.PI / 360) / Math.Max(metres, 1), RingLeast, RingMost);

    /// <summary>A faint light on her body, where a bolt that is shot now would hold.</summary>
    internal void Glint(IWildPen pen, HarpoonModel m, float x, float y)
    {
        foreach (var (wide, share) in (ReadOnlySpan<(float, double)>)[(30, 0.10), (17, 0.2), (7, 0.75)])
        {
            pen.Alpha = m.Alpha * m.Holds * m.Loaded * share;
            pen.Fill(new(x - wide / 2, y - wide / 2, wide, wide), wide > 10 ? Hot : Ink, wide / 2);
        }
    }

    /// <summary>What has become of a shot, in words; and one that holds her has four more lines across the middle, for whoever doesn't read.</summary>
    internal void Word(IWildPen pen, HarpoonModel m, float x, float y)
    {
        var alpha = m.WordAlpha;
        if (alpha <= 0 || m.Word is not var (came, metres)) return;
        var hit = came == HarpoonCame.Hit;
        if (hit)
            foreach (var (right, down) in (ReadOnlySpan<(int, int)>)[(-1, -1), (1, -1), (-1, 1), (1, 1)])
                for (var i = 0; i < 6; i++) Mark(pen, x + right * (14 + i * 3) - 2, y + down * (14 + i * 3) - 2, 4, 4, Gold, alpha);
        pen.Alpha = alpha;
        Says(pen, HarpoonShot.Words(came, metres, text), x, y + WordBelow, WordHigh, hit ? Gold : Sorry);
    }

    internal void Keys(IWildPen pen, HarpoonModel m, float x, float y, Func<RideAction, string?> named)
    {
        pen.Alpha = m.Alpha * (0.45 + 0.55 * m.Loaded);
        KeyCap.Line(pen, null, text("key/attack", []), text("harpoon/shoot", []), x, y);
        pen.Alpha = m.Alpha;
        KeyCap.Line(pen, named(RideAction.Interact), text("key/interact", []), text("harpoon/let-go", []), x, y + KeyCap.LineHeight + 6);
    }
}
