// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Whether a screen shows a dragon's jaws. <see cref="NotYet"/>: ask at the next step. <see cref="Nowhere"/>: she isn't drawn here. <see cref="Unknown"/>: this game can't tell.</summary>
internal enum JawsSeen { Drawn, NotYet, Nowhere, Unknown }

/// <summary>What <see cref="DragonBreaths"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IBreathScreen
{
    /// <summary>The place in her mouth where the fire begins, and the way her jaws point, as this screen draws them now.</summary>
    JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way);
    /// <summary>The middle between her open jaws below that place (<see cref="DragonKinds.Throat"/>), as this screen draws it now; null if it doesn't know.</summary>
    WorldPosition? Throat(EntityId body);

    /// <summary>Begins one of our effects that goes on until it is ended. Its up is turned into <paramref name="turn"/>.</summary>
    /// <returns>None, if it can't be shown now.</returns>
    /// <param name="size">1: as big as it is made, for a dragon in full size.</param>
    VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told);
    void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told);
    /// <summary>One that ends by itself.</summary>
    void Once(string look, WorldPosition at, Quaternion turn, float size);
    /// <summary>A fire of so many seconds on uneven ground: <paramref name="ground"/> is how much higher than <paramref name="at"/> it stands at seven bearings.</summary>
    void Lies(string look, WorldPosition at, float seconds, IReadOnlyList<float> ground) => Once(look, at, Quaternion.Identity, 1);
    /// <summary>The ground burns here for so many seconds, and its light reaches so many metres (<see cref="GroundLights"/>).</summary>
    void Burns(WorldPosition at, double seconds, float metres);

    /// <summary>The fire: from her mouth to a place in the world, so many metres. <paramref name="splashes"/>: that is where it meets the ground.</summary>
    VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes);
    void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes);

    /// <param name="atOnce">What there is of it goes too, and doesn't burn out first.</param>
    void End(VfxHandle look, bool atOnce);
}

/// <summary>What the effects at her jaws have to know while they run (shaders/maw.hlsl).</summary>
/// <param name="Far">number0: how far she is, or how it ended.</param>
/// <param name="Down">number1: metres from her mouth to the ground, 0 if there is none near.</param>
/// <param name="Bright">How bright all of it is, its light too.</param>
internal readonly record struct BreathTold(float Far, float Down, float Bright)
{
    internal const float BurstsOut = -1, BrokenOff = -2;
}

/// <summary>
/// The breath of the dragons on one player's screen. The server says when she draws breath, when it bursts out and when it goes out (<see cref="DragonBreathWord"/>); where her
/// jaws are and where they point is taken from what this screen draws, at every step. So the fire comes out of her mouth in every clip and at every distance, and whoever comes
/// near while she burns sees it there too.
/// </summary>
internal sealed class DragonBreaths(IBreathScreen screen)
{
    /// <summary>Seconds in which one sees her draw breath; if it takes her longer, only the last of it.</summary>
    internal const double Draws = 1.7;
    /// <summary>So bright is the glow before the first ember, and how much of its way it goes when nobody knows how long it takes.</summary>
    private const float First = 0.2f, Held = 0.8f;
    /// <summary>Seconds after which a breath goes out whose end was never heard of.</summary>
    internal const double Late = 1.5, LateUnknown = 14;
    /// <summary>After the fire: the glow dies down, then she coughs smoke for a while.</summary>
    internal const double Dims = 0.45, Coughs = 0.35, CoughsFor = 1.2;
    /// <summary>So long after it burst out the burst is still shown to whoever sees her only now.</summary>
    private const double Fresh = 0.3;
    /// <summary>The fire goes on beyond the reach in which it hurts until it meets the ground, for so many metres.</summary>
    private const float Further = 8;
    /// <summary>Metres by which the fire would begin further out before a mouth of no size at all (out/dragon/fx, size.py).</summary>
    internal const float Ahead = 1.4f;
    /// <summary>Seconds between two blasts of one fire that lifts off and comes down again, and between two showers of splinters from a wall it stays on.</summary>
    internal const double BlastsEvery = 0.8, BreaksEvery = 0.5;
    /// <summary>Seconds after which one knows whether an aimed fire digs here, and metres from the surface to where the trench glows.</summary>
    internal const double KnowsAfter = 0.3, TrenchDeep = 1.2;
    /// <summary>Metres from the middle of a trench to the flames on its edges: it is about four wide.</summary>
    internal const float ScarAside = 3.1f;

    /// <summary>Flames a second in one of these strips (dragon-scar in blocks/dragon.vfx.json).</summary>
    internal const double ScarsEvery = 6;
    /// <summary>One light for so many metres of burning trail, and the next at the same place after so many seconds: it comes as the last one goes, so that nothing pumps. No two within <see cref="LightsApart"/> seconds:
    /// one shines for 4.6 (dragon-trail-light), so that there are never more than twelve of one fire.</summary>
    internal const double LightsEvery = 9, LightsAgain = 3.4, LightsApart = 0.4;
    /// <summary>Seconds that one shines.</summary>
    internal const double LightsFor = 4.6;
    /// <summary>The ground has turned by eight degrees: what lies flat begins anew, for all of it lies as the effect does. What has burnt there until then burns on for up to nine seconds as an effect of its own. So over rough ground that comes
    /// <see cref="TiltsEvery"/> seconds after the last time at the earliest, or once the ground has turned by fourteen degrees: farther and the outer flames would stand half a metre over it or in it.</summary>
    internal const float Tilts = 0.99f, TiltsMost = 0.97f;
    internal const double TiltsEvery = 0.5;
    internal static bool Tilted(Vector3 lies, Vector3 lay, double since, double now) => Vector3.Dot(lies, lay) is var same && (same < TiltsMost || same < Tilts && now - since >= TiltsEvery);
    /// <summary>Metres a second from which on she flies too fast for what stays where it was born before her mouth, and seconds over which that is seen: in the sweep on the ground her head alone goes at 20 for a moment, just as the fire comes.</summary>
    private const double Quick = 12, FliesOver = 0.6;
    /// <summary>Metres: the shortest a jet gets.</summary>
    internal const float Shortest = 2.5f;

    /// <summary>Seconds in which the fire follows a rider's aim from one word of the server to the next, and after which an aim nobody says any more counts for nothing.</summary>
    private const double Follows = 0.05, AimFor = 0.6;
    /// <summary>Metres from the ground, as the server has said it lies, within which the end of an aimed fire leaves it scorched: further up it is a wall.</summary>
    private const float ByGround = 2.5f;

    private sealed class Breath(DragonBreathWord word)
    {
        /// <summary>Where its rider aims it, when that was said last, and as the fire has followed so far.</summary>
        internal DragonAimWord? Aim;
        internal double AimedAt;
        /// <summary>Somebody has aimed it: she is tamed, and that she stays.</summary>
        internal bool Tamed;
        internal Vector3 Off;
        internal DragonBreathWord Word = word;
        internal DragonPhase Phase;
        /// <summary>When this phase began and when it ought to end.</summary>
        internal double Since, Until;
        internal bool Known, Burned, Coughed;
        internal VfxHandle Drawn, Glow, Fire, Smoke;
        internal float Metres;
        /// <summary>From where to where it burns on this screen; null as long as it doesn't. And whether somebody has felt already that it burst out.</summary>
        internal (WorldPosition From, WorldPosition To)? Line;
        internal bool Felt;
        /// <summary>What goes along with the end of the fire: the strike itself, and what it leaves behind.</summary>
        internal VfxHandle Strike, Left;
        internal string StrikeIs = "", LeftIs = "";
        /// <summary>How what it leaves lies: that stays as it began, or what lies there already would turn with it.</summary>
        internal Vector3 LeftUp;
        internal double LeftSince, ScarSince;
        /// <summary>Burnt earth on both sides of a trench, how it lies, and which way the trench goes: from the last place to this one.</summary>
        internal VfxHandle ScarOne, ScarOther;
        internal string ScarOneIs = "", ScarOtherIs = "";
        internal Vector3 ScarUp, Goes;
        internal float ScarWide = 1;
        internal WorldPosition? EndWas;
        internal double EndRuns;
        internal WorldPosition? GoesFrom;
        /// <summary>When it came down on something, when it last was on something, and when a blast and a breaking wall were shown last.</summary>
        /// <summary>Where the last light of its trail stands, and since when.</summary>
        internal WorldPosition LitAt;
        internal double LitSince = double.NegativeInfinity;
        internal double StruckAt = double.NaN, OnIt = double.NegativeInfinity, BlastAt = double.NegativeInfinity, BrokeAt = double.NegativeInfinity;
        /// <summary>A point that follows her mouth slowly, and since when: how far it has fallen behind says how fast she flies, and nothing of how fast she throws her head round.</summary>
        internal WorldPosition? Slow;
        internal double SlowSince;
        internal double WaitsSince = double.NaN;
    }

    private readonly ConcurrentQueue<DragonBreathWord> _heard = new();
    private readonly ConcurrentQueue<DragonAimWord> _aims = new();
    private readonly Dictionary<EntityId, Breath> _breaths = [];
    private double _now = double.NaN;

    /// <summary>Any thread.</summary>
    internal void Hear(DragonBreathWord word)
    {
        if (word.Sound) _heard.Enqueue(word);
    }

    /// <summary>Any thread.</summary>
    internal void Hear(DragonAimWord word)
    {
        if (word.Sound) _aims.Enqueue(word);
    }

    internal bool Any => !_heard.IsEmpty || !_aims.IsEmpty || _breaths.Count > 0;

    /// <summary>A fire that nobody aims is on the ground: a wild one's.</summary>
    internal bool WildBurns => _breaths.Values.Any(static b => b.Aim is null && !b.Strike.IsNone);

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    internal void Step(double now)
    {
        var passed = double.IsNaN(_now) ? 0 : Math.Clamp(now - _now, 0, 0.25);
        _now = now;
        while (_heard.TryDequeue(out var word)) Take(word, now);
        while (_aims.TryDequeue(out var aim))
            if (_breaths.TryGetValue(aim.Body, out var aimed))
            {
                if (aimed.Aim is null) aimed.Off = aim.Off;
                (aimed.Aim, aimed.AimedAt, aimed.Tamed) = (aim, now, true);
            }
        foreach (var (body, breath) in _breaths)
            if (!Step(body, breath, now, passed)) _breaths.Remove(body);
    }

    /// <summary>Metres from a place to the nearest fire that burns on this screen, and whether it burst out since this was last asked; null: none burns.</summary>
    internal (double Away, bool Bursts)? Near(WorldPosition here)
    {
        (double Away, bool Bursts)? near = null;
        foreach (var breath in _breaths.Values)
        {
            if (breath.Line is not { } line) continue;
            var (along, to) = (Off(line.From, line.To), Off(line.From, here));
            var share = Math.Clamp(Vector3.Dot(to, along) / Math.Max(0.01f, along.LengthSquared()), 0, 1);
            var away = (double)(to - along * share).Length();
            if (near is not { } last || away < last.Away) near = (away, !breath.Felt);
            breath.Felt = true;
        }
        return near;

        static Vector3 Off(WorldPosition from, WorldPosition to) => new((float)(to.X - from.X), (float)(to.Y - from.Y), (float)(to.Z - from.Z));
    }

    private void Take(DragonBreathWord word, double now)
    {
        var known = _breaths.TryGetValue(word.Body, out var breath);
        if (word.Phase == DragonPhase.Over)
        {
            if (known) Over(breath!, now);
            return;
        }
        // The same again: she has moved on, or both of two who may say it did.
        if (known && breath!.Phase == word.Phase)
        {
            breath.Word = word;
            if (word.Seconds > 0) Lasts(breath, word, now);
            return;
        }
        if (!known || breath!.Phase == DragonPhase.Over)
        {
            // A new one, though the smoke of the last still comes out of her mouth.
            if (known) Drop(breath!, false);
            _breaths[word.Body] = breath = new(word);
        }
        (breath.Word, breath.Phase, breath.Since) = (word, word.Phase, now);
        Lasts(breath, word, now);
    }

    private static void Lasts(Breath breath, DragonBreathWord word, double now)
    {
        breath.Known = word.Seconds > 0;
        breath.Until = now + (breath.Known ? word.Seconds : LateUnknown);
    }

    private static void Over(Breath breath, double now)
    {
        if (breath.Phase == DragonPhase.Over) return;
        (breath.Burned, breath.Phase, breath.Since) = (breath.Phase == DragonPhase.Now, DragonPhase.Over, now);
    }

    /// <returns>False: nothing of it is left.</returns>
    private bool Step(EntityId body, Breath breath, double now, double passed)
    {
        if (breath.Phase != DragonPhase.Over && now > breath.Until + (breath.Known ? Late : 0)) Over(breath, now);
        var since = now - breath.Since;
        breath.Line = null;
        if (breath.Phase == DragonPhase.Over && since > (breath.Burned ? Coughs + CoughsFor : Dims))
        {
            Drop(breath, false);
            return false;
        }

        var seen = screen.Jaws(body, out var mouth, out var way);
        // The first answer comes a step after the first question. If it never comes, the server's word has to do.
        if (seen != JawsSeen.NotYet) breath.WaitsSince = double.NaN;
        else if (double.IsNaN(breath.WaitsSince)) breath.WaitsSince = now;
        else if (now - breath.WaitsSince > 0.5) seen = JawsSeen.Unknown;
        switch (seen)
        {
            case JawsSeen.NotYet:
                return true;
            case JawsSeen.Nowhere:
                Drop(breath, true);
                return true;
            case JawsSeen.Unknown:
                (mouth, way) = (breath.Word.Mouth, breath.Word.Way);
                break;
        }

        if (breath.Aim is { } aim)
        {
            // It goes where its rider aims, whichever way her jaws point in this clip.
            if (now - breath.AimedAt > AimFor) breath.Aim = null;
            else
            {
                breath.Off += (aim.Off - breath.Off) * (float)(1 - Math.Exp(-passed / Follows));
                if (breath.Off.LengthSquared() > 0.01f) way = Vector3.Normalize(breath.Off);
            }
        }
        var quick = Flies(breath, mouth, now, passed);
        var off = new Vector3((float)(mouth.X - breath.Word.Mouth.X), (float)(mouth.Y - breath.Word.Mouth.Y), (float)(mouth.Z - breath.Word.Mouth.Z));
        var down = breath.Word.Ground is { } under ? Math.Max(0, under.Under(off)) : 0;
        var turn = Up(way);
        // A tamed one opens her jaws wide, and her fire begins in the middle between them. What it meets is counted from the joint still, as the server does.
        var throat = breath.Tamed && seen == JawsSeen.Drawn ? screen.Throat(body) ?? mouth : mouth;
        switch (breath.Phase)
        {
            case DragonPhase.Sign:
                var far = breath.Known ? 1 - (breath.Until - now) / Math.Min(Draws, breath.Until - breath.Since) : Held * since / Draws;
                if (far <= 0) break;
                var told = new BreathTold((float)Math.Min(far, breath.Known ? 1 : Held), down, 1);
                Shows(ref breath.Drawn, DragonKinds.Draws, throat, turn, breath.Word.Size, told);
                Shows(ref breath.Glow, DragonKinds.Maw, throat, turn, breath.Word.Size, told with { Bright = First + (1 - First) * told.Far });
                break;
            case DragonPhase.Now:
                Burns(breath, mouth, throat, way, off, turn, down, quick, now, passed);
                break;
            default:
                // Broken off before it came: what was on its way to her jaws sinks, and no smoke comes after.
                if (!breath.Drawn.IsNone) Ends(ref breath.Drawn, throat, turn, new(breath.Burned ? BreathTold.BurstsOut : BreathTold.BrokenOff, down, 1));
                Ends(ref breath.Fire, false);
                Lifts(breath);
                if (since < Dims) { if (!breath.Glow.IsNone) screen.Tell(breath.Glow, throat, turn, Dying((float)(1 - since / Dims))); }
                else Ends(ref breath.Glow, true);
                if (!breath.Burned || since < Coughs) break;
                if (!breath.Coughed) (breath.Coughed, breath.Smoke) = (true, screen.Begin(DragonKinds.Coughs, throat, turn, breath.Word.Size, new(1, down, 1)));
                else if (!breath.Smoke.IsNone) screen.Tell(breath.Smoke, throat, turn, new(1, down, 1));
                break;
        }
        return true;

        static BreathTold Dying(float left) => new(left, 0, left * left);
    }

    private void Burns(Breath breath, WorldPosition mouth, WorldPosition throat, Vector3 way, Vector3 off, Quaternion turn, float down, double quick, double now, double passed)
    {
        var since = now - breath.Since;
        if (!breath.Drawn.IsNone) Ends(ref breath.Drawn, throat, turn, new(BreathTold.BurstsOut, down, 1));
        var most = breath.Word.Reach + Further;
        var meets = breath.Aim is { } aim ? aim.Strikes ? Math.Max(breath.Off.Length(), Shortest) : (float?)null
            : breath.Word.Ground?.Meets(off, way) is { } ground && ground <= most ? Math.Max(ground, Shortest) : null;
        var metres = meets ?? (breath.Aim is null ? breath.Word.Reach : breath.Off.Length());
        // One that a rider lights flies there, as fast as the server counts it: it comes down on nothing before it has got to it.
        if (breath.Aim is not null && Math.Max(Shortest, since * OwnNumbers.JetSpeed) is var got && got < metres) (metres, meets) = ((float)got, null);
        // The ground is a guess, and one guess follows the other: the end of the fire goes from here to there and doesn't jump. Where it is aimed that is done already, and twice would leave it metres behind.
        breath.Metres = breath.Fire.IsNone || breath.Aim is not null ? metres : breath.Metres + (metres - breath.Metres) * (float)(1 - Math.Exp(-passed / 0.06));
        WorldPosition to = new(mouth.X + way.X * breath.Metres, mouth.Y + way.Y * breath.Metres, mouth.Z + way.Z * breath.Metres);
        // The game draws this fire in one size only. Before a smaller mouth it begins a little further out, so that it rolls back over her head no more than over a big one.
        var ahead = Math.Clamp((1 - breath.Word.Size) * Ahead, 0, 1);
        WorldPosition from = new(throat.X + way.X * ahead, throat.Y + way.Y * ahead, throat.Z + way.Z * ahead);
        if (breath.Fire.IsNone)
        {
            // Whoever sees her only now, in the middle of it, sees no burst; and one that flies fast would leave it behind at once.
            if (since < Fresh && quick < Quick) screen.Once(DragonKinds.Bursts, throat, turn, breath.Word.Size);
            breath.Burned = true;
            breath.Fire = screen.Fire(from, to, breath.Metres - ahead, meets is not null);
        }
        else screen.Aim(breath.Fire, from, to, breath.Metres - ahead, meets is not null);
        Shows(ref breath.Glow, DragonKinds.Maw, throat, turn, breath.Word.Size, new(1, down, 1));
        breath.Line = (mouth, to);
        var lies = breath.Word.Ground is { } plane && (breath.Aim is null || Math.Abs(plane.Under(off + way * breath.Metres)) <= ByGround) ? plane.Normal : Vector3.UnitY;
        Strikes(breath, meets is null ? FireEnds.Air : breath.Aim?.Ends ?? FireEnds.Ground, to, lies, way, Wide(breath.Metres), Runs(breath, to, quick, passed), now);
    }

    /// <summary>Where the fire comes down: flames and earth that go along with it, a blast at its first touch, and what it leaves behind.</summary>
    private void Strikes(Breath breath, FireEnds ends, WorldPosition to, Vector3 lies, Vector3 way, float wide, double runs, double now)
    {
        if (ends == FireEnds.Air)
        {
            Lifts(breath);
            return;
        }
        var first = double.IsNaN(breath.StruckAt);
        if (first) breath.StruckAt = now;
        breath.OnIt = now;
        var strike = ends == FireEnds.Water ? DragonKinds.Steam : DragonKinds.Strike;
        Shows(ref breath.Strike, ref breath.StrikeIs, strike, to, Quaternion.Identity, wide);
        if (first && ends != FireEnds.Water && now - breath.BlastAt > BlastsEvery)
        {
            breath.BlastAt = now;
            screen.Once(DragonKinds.Blast, to, Up(lies), Blows(breath.Metres));
        }
        if (ends == FireEnds.Breaks && now - breath.BrokeAt > BreaksEvery)
        {
            breath.BrokeAt = now;
            // Out of the wall, back to where the fire comes from, and a little up.
            screen.Once(DragonKinds.Breaks, to, Up(Vector3.Normalize(new Vector3(-way.X, Math.Max(0, -way.Y), -way.Z) + new Vector3(0, 0.6f, 0))), 1);
        }
        var left = ends switch { FireEnds.Ground => DragonKinds.Trail, FireEnds.Digs => DragonKinds.Trench, _ => "" };
        // Whether the ground is dug up is known only with the first blow: nothing flat may hang over the hole then.
        if (left == DragonKinds.Trail && breath.Aim is not null && now - breath.StruckAt < KnowsAfter) left = "";
        // Where the ground was before it was dug: whoever holds her fire on one place burns at the bottom of a hole.
        WorldPosition top = new(to.X, to.Y + (breath.Aim?.Deep ?? 0), to.Z);
        Scars(breath, left == DragonKinds.Trench, top, lies, way, runs);
        if (left == DragonKinds.Trench) (lies, to) = (Vector3.UnitY, top);
        if (!breath.Left.IsNone && Tilted(lies, breath.LeftUp, breath.LeftSince, now)) Ends(ref breath.Left, false);
        if (breath.Left.IsNone) (breath.LeftUp, breath.LeftSince) = (lies, now);
        var up = breath.LeftUp;
        // A hand's breadth over the ground, or what lies flat would sink into it; in a trench as deep as that is.
        var high = left == DragonKinds.Trench ? -TrenchDeep : 0.08;
        Shows(ref breath.Left, ref breath.LeftIs, left, new(to.X + up.X * high, to.Y + up.Y * high, to.Z + up.Z * high), left == DragonKinds.Trail ? Up(up) : Quaternion.Identity);
        if (left == "" || now - breath.LitSince < LightsApart || now - breath.LitSince < LightsAgain && breath.LitAt.DistanceTo(to) < LightsEvery) return;
        (breath.LitAt, breath.LitSince) = (to, now);
        screen.Burns(to, LightsFor, 12);
    }

    private static double Flies(Breath breath, WorldPosition mouth, double now, double passed)
    {
        if (breath.Slow is not { } slow)
        {
            (breath.Slow, breath.SlowSince) = (mouth, now);
            return 0;
        }
        var share = 1 - Math.Exp(-passed / FliesOver);
        slow = new(slow.X + (mouth.X - slow.X) * share, slow.Y + (mouth.Y - slow.Y) * share, slow.Z + (mouth.Z - slow.Z) * share);
        breath.Slow = slow;
        var seen = 1 - Math.Exp(-(now - breath.SlowSince) / FliesOver);
        return seen > 0 ? slow.DistanceTo(mouth) / (FliesOver * seen) : 0;
    }

    /// <summary>Nothing flat may lie over the trench, so its burnt edges are two strips beside it.</summary>
    private void Scars(Breath breath, bool digs, WorldPosition top, Vector3 lies, Vector3 way, double runs)
    {
        var from = breath.GoesFrom ?? top;
        var went = new Vector3((float)(top.X - from.X), 0, (float)(top.Z - from.Z));
        if (breath.GoesFrom is null || went.Length() > 0.3f)
        {
            breath.GoesFrom = top;
            if (went.Length() is > 0.3f and < 12) breath.Goes = Vector3.Normalize(went);
        }
        if (!digs)
        {
            Ends(ref breath.ScarOne, false);
            Ends(ref breath.ScarOther, false);
            return;
        }
        if (breath.Goes == Vector3.Zero) breath.Goes = way with { Y = 0 } is var ahead && ahead.Length() > 0.05f ? Vector3.Normalize(ahead) : Vector3.UnitZ;
        if (!breath.ScarOne.IsNone && Tilted(lies, breath.ScarUp, breath.ScarSince, _now))
        {
            Ends(ref breath.ScarOne, false);
            Ends(ref breath.ScarOther, false);
        }
        if (breath.ScarOne.IsNone) (breath.ScarUp, breath.ScarWide, breath.ScarSince) = (lies, Broad(runs), _now);
        var up = breath.ScarUp;
        var side = new Vector3(breath.Goes.Z, 0, -breath.Goes.X) * (ScarAside + (breath.ScarWide - 1));
        // On a slope one of them lies higher than the other.
        side.Y = -(up.X * side.X + up.Z * side.Z) / Math.Max(up.Y, 0.3f);
        // Where one side has a gap the other has none, or fast flight would leave pairs of spots.
        var back = breath.Goes * (float)Math.Min(runs / ScarsEvery / 2, 2);
        back.Y = -(up.X * back.X + up.Z * back.Z) / Math.Max(up.Y, 0.3f);
        Shows(ref breath.ScarOne, ref breath.ScarOneIs, DragonKinds.Scar, Beside(1, Vector3.Zero), Up(up), breath.ScarWide);
        Shows(ref breath.ScarOther, ref breath.ScarOtherIs, DragonKinds.Scar, Beside(-1, back), Up(up), breath.ScarWide);

        WorldPosition Beside(int which, Vector3 later) => new(top.X + side.X * which - later.X + up.X * 0.1, top.Y + side.Y * which - later.Y + up.Y * 0.1, top.Z + side.Z * which - later.Z + up.Z * 0.1);
    }

    /// <summary>It comes down on nothing any more: what burns there burns out by itself.</summary>
    private void Lifts(Breath breath)
    {
        Ends(ref breath.Strike, false);
        Ends(ref breath.Left, false);
        Ends(ref breath.ScarOne, false);
        Ends(ref breath.ScarOther, false);
        (breath.GoesFrom, breath.EndWas) = (null, null);
        // Over an edge and down again is one strike.
        if (_now - breath.OnIt > 0.3) breath.StruckAt = double.NaN;
    }

    /// <summary>Metres a second at which the end of the fire runs over the ground: with her as she flies, or because she turns her head. As fast as she flies as long as nothing else is known.</summary>
    private static double Runs(Breath breath, WorldPosition to, double quick, double passed)
    {
        if (breath.EndWas is not { } was) breath.EndRuns = quick;
        else if (passed > 0) breath.EndRuns += (Math.Min(was.DistanceTo(to) / passed, 90) - breath.EndRuns) * (1 - Math.Exp(-passed / 0.08));
        breath.EndWas = to;
        return breath.EndRuns;
    }

    /// <summary>The faster the end of the fire runs, the farther the pieces of burnt earth lie from each other, and the larger they are, or the strip would fall apart into spots.</summary>
    internal static float Broad(double runs) => (float)Math.Clamp(runs / 25, 1, 1.7);

    /// <summary>The first blow: whoever sits on her sees it from above and from afar, so it runs out farther over the ground the farther away it is. As it is made up to 20 metres.</summary>
    internal static float Blows(float metres) => Math.Clamp(1 + (metres - 20) / 40, 1, 1.8f);

    /// <summary>The farther a jet has come the wider it strikes: as it is made up to 40 metres, half as big again from 60 on.</summary>
    internal static float Wide(float metres) => Math.Clamp(metres / 40, 1, 1.5f);

    /// <summary>One of these at a time: another in its place begins as the first is let go. None: "".</summary>
    private void Shows(ref VfxHandle look, ref string is_, string name, WorldPosition at, Quaternion turn, float size = 1)
    {
        if (is_ != name) Ends(ref look, false);
        is_ = name;
        if (name.Length > 0) Shows(ref look, name, at, turn, size, new(1, 0, 1));
    }

    private void Shows(ref VfxHandle look, string name, WorldPosition mouth, Quaternion turn, float size, in BreathTold told)
    {
        if (look.IsNone) look = screen.Begin(name, mouth, turn, size, told);
        else screen.Tell(look, mouth, turn, told);
    }

    private void Ends(ref VfxHandle look, WorldPosition mouth, Quaternion turn, in BreathTold told)
    {
        screen.Tell(look, mouth, turn, told);
        Ends(ref look, false);
    }

    private void Ends(ref VfxHandle look, bool atOnce)
    {
        if (!look.IsNone) screen.End(look, atOnce);
        look = VfxHandle.None;
    }

    private void Drop(Breath breath, bool atOnce)
    {
        Ends(ref breath.Drawn, atOnce);
        Ends(ref breath.Glow, true);
        Ends(ref breath.Fire, atOnce);
        Ends(ref breath.Strike, atOnce);
        Ends(ref breath.Left, atOnce);
        Ends(ref breath.ScarOne, atOnce);
        Ends(ref breath.ScarOther, atOnce);
        Ends(ref breath.Smoke, atOnce);
    }

    /// <summary>The mod goes.</summary>
    internal void End()
    {
        foreach (var breath in _breaths.Values) Drop(breath, true);
        _breaths.Clear();
        _heard.Clear();
        _aims.Clear();
    }

    /// <summary>Turns an effect's up into this way, by the shortest turn.</summary>
    internal static Quaternion Up(Vector3 way) =>
        way.Y < -0.9999f ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI) : Quaternion.Normalize(new(Vector3.Cross(Vector3.UnitY, way), 1 + way.Y));
}
