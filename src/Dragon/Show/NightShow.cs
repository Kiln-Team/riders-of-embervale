// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the server says of a dragon in the Stolen Night. Nothing at all: she has taken it off, or she is gone.</summary>
[Flags]
internal enum NightSeen : byte
{
    Nothing = 0,
    Worn = 1,
    Night = 2,
    Ridden = 4,
    /// <summary>On her feet, and not walking.</summary>
    Still = 8,
    /// <summary>Her long dive with shut wings.</summary>
    Shuts = 16,
    /// <summary>The server shows less (<see cref="EffectsAmount.Reduced"/>).</summary>
    Less = 32,
    /// <summary>Said once each: her boost begins; and <see cref="NightStars.Missing"/> for its rider's first night on her.</summary>
    Boosts = 64,
    First = 128,
}

/// <param name="Size">1: as large as she is made.</param>
/// <param name="Way">Metres a second in the world's axes, while her wings are shut; otherwise nothing.</param>
/// <param name="Moon">Seconds since night fell while somebody sat on her; less than 0: it didn't.</param>
internal sealed record DragonNightWord(EntityId Body, NightSeen What, float Size, Vector3 Way, float Moon) : INetMessage<DragonNightWord>
{
    public void Encode(NetWriter w) => w.Entity(Body).Byte((byte)What).Single(Size).Single(Way.X).Single(Way.Y).Single(Way.Z).Single(Moon);
    public static DragonNightWord Decode(ref NetReader r) => new(r.Entity(), (NightSeen)r.Byte(), r.Single(), new(r.Single(), r.Single(), r.Single()), r.Single());

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => !Body.IsNone && DragonFeel.CanBe(Size) && Way.Length() is >= 0 and < 200 && float.IsFinite(Moon);
}

/// <summary>What <see cref="NightShow"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface INightScreen
{
    /// <summary>That place of her body and how it is turned, as this screen draws it now; null if it doesn't know.</summary>
    (WorldPosition At, Quaternion Turn)? Drawn(EntityId body, Slot slot);
    /// <param name="offset">Metres in the slot's own axes.</param>
    /// <param name="numbers">number0 to number7; NaN: not told.</param>
    /// <param name="lasts">Seconds; null: until it is ended.</param>
    VfxHandle Begin(string look, EntityId body, Slot on, Vector3 offset, float size, float count, ReadOnlySpan<float> numbers, double? lasts);
    void Tell(VfxHandle look, ReadOnlySpan<float> numbers);
    void End(VfxHandle look, bool atOnce);
}

/// <summary>
/// The stars of the Stolen Night on one player's screen (out/dragon/armour/fx/NIGHT.md). The server says which dragon wears it, whether it is night and what she does; each game looks at how it draws
/// her wings and tells every look so, in every step it plays.
/// </summary>
internal sealed class NightShow(INightScreen screen, Random by)
{
    /// <summary>Seconds after which nothing of her is left when the server says no more: it says it again every second.</summary>
    internal const double Silence = DragonCharges.Silence;
    /// <summary>Seconds each of these plays.</summary>
    internal const double MoonLasts = 61, ShootsFor = 0.8, GlintFor = 0.4, MissingFor = 2.1;
    /// <summary>Seconds for which a moment waits until she is drawn.</summary>
    private const double Waits = 1;
    /// <summary>Seconds without her on this screen after which what hangs on her is let go of: she was out of sight, not only being drawn anew.</summary>
    internal const double Lost = 0.5;
    /// <summary>Of the stars of her fire and of the dive, where the server shows less.</summary>
    private const float Fewer = 0.5f;

    private sealed class Hers
    {
        internal NightSeen What;
        internal float Size = 1;
        internal Vector3 Way;
        internal double HeardAt;
        /// <summary>When night fell, by this game's clock.</summary>
        internal double? MoonSince;
        internal HeldFire? Fire;
        internal readonly VfxHandle[] Figures = new VfxHandle[NightStars.Figures.Count], Wake = new VfxHandle[NightStars.WakeAt.Count];
        internal VfxHandle Moon;
        /// <summary>The short ones that are playing on her wings, and those that wait to be drawn.</summary>
        internal readonly List<(VfxHandle Look, NightFigure On, double Until)> Playing = [];
        internal readonly List<(string Look, NightFigure On, double For, double Until)> Due = [];
        internal double GlintAt;
        internal (int Figure, int Before) Glinted = (-1, -1);
        /// <summary>When this screen had her last, while something was to be shown on her.</summary>
        internal double SeenAt = double.NegativeInfinity;

        internal float Count => (What & NightSeen.Less) != 0 ? Fewer : 1;
    }

    private readonly ConcurrentQueue<DragonNightWord> _words = new();
    private readonly ConcurrentQueue<DragonChargeWord> _charges = new();
    private readonly Dictionary<EntityId, Hers> _all = [];
    private readonly Dictionary<EntityId, HeldFire> _fires = [];
    private readonly Dictionary<Slot, (WorldPosition At, Quaternion Turn)> _drawn = [];

    /// <summary>Any thread.</summary>
    internal void Hear(DragonNightWord word)
    {
        if (word.Sound) _words.Enqueue(word);
    }

    /// <summary>Any thread.</summary>
    internal void Hear(DragonChargeWord word)
    {
        if (word.Sound) _charges.Enqueue(word);
    }

    internal bool Any => !_words.IsEmpty || !_charges.IsEmpty || _all.Count > 0 || _fires.Count > 0;

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    internal void Step(double now)
    {
        while (_words.TryDequeue(out var word)) Take(word, now);
        while (_charges.TryDequeue(out var word))
            if (HeldFire.Hears(_fires.GetValueOrDefault(word.Body), word, now) is { } fire) _fires[word.Body] = fire;
        foreach (var (body, fire) in _fires)
        {
            fire.Silence(now);
            if (Told(fire, now) is null) _fires.Remove(body);
        }
        foreach (var (body, hers) in _all)
        {
            if (now - hers.HeardAt <= Silence) Shows(body, hers, now);
            else
            {
                Drop(hers);
                _all.Remove(body);
            }
        }
    }

    private void Take(DragonNightWord word, double now)
    {
        if ((word.What & NightSeen.Worn) == 0)
        {
            if (_all.Remove(word.Body, out var gone)) Drop(gone);
            return;
        }
        if (!_all.TryGetValue(word.Body, out var hers)) _all[word.Body] = hers = new();
        // Each look was told how big she is as it began, and what is told of her wings goes by the size she has now.
        else if (hers.Size != word.Size) LetsGo(hers);
        (hers.What, hers.Size, hers.Way, hers.HeardAt) = (word.What, word.Size, word.Way, now);
        // Counted here from the first word on: a later one comes a little late, and not always equally late.
        hers.MoonSince = word.Moon < 0 ? null : hers.MoonSince is { } since && Math.Abs(now - since - word.Moon) < 0.5 ? since : now - word.Moon;
        if ((word.What & NightSeen.Boosts) != 0)
            foreach (var way in NightStars.Ways) hers.Due.Add((NightStars.Shoots, way, ShootsFor, now + Waits));
        if ((word.What & NightSeen.First) != 0) hers.Due.Add((NightStars.Missing, NightStars.Unfinished, MissingFor, now + Waits));
    }

    private static (float Far, float Ended)? Told(HeldFire fire, double now) => fire.Phase == DragonPhase.Sign
        ? NightStars.Told(now - fire.Since, null, false)
        : NightStars.Told(fire.Held, now - fire.Ended, fire.Phase == DragonPhase.Now);

    private void Shows(EntityId body, Hers hers, double now)
    {
        Span<float> numbers = stackalloc float[8];
        // Her slots are asked for once in a step, and only when something needs them.
        var asked = false;
        bool Lies(NightFigure figure, Span<float> says)
        {
            if (!asked)
            {
                asked = true;
                _drawn.Clear();
                foreach (var slot in NightStars.Slots)
                    if (screen.Drawn(body, slot) is { } at) _drawn[slot] = at;
            }
            says.Fill(float.NaN);
            return figure.Lies(_drawn, hers.Size, says.Slice(1, NightFigure.Numbers));
        }

        var fire = _fires.GetValueOrDefault(body);
        var moon = (hers.What & NightSeen.Ridden) != 0 && hers.MoonSince is { } fell && now - fell < MoonLasts ? now - fell : double.NaN;
        // The game takes no effect on a body it doesn't have here, and ends those on one that goes out of its sight; nothing says so. So none is begun until she is here,
        // and after she was away all of them are begun anew. Only asked while there is something to show.
        var here = false;
        if (fire is not null || (hers.What & NightSeen.Shuts) != 0 || !double.IsNaN(moon))
        {
            here = screen.Drawn(body, NightStars.Seat) is not null;
            if (here && now - hers.SeenAt > Lost) LetsGo(hers);
            if (here) hers.SeenAt = now;
        }

        // Her fire: eight figures. A new one while the old is still coming back begins anew, and one that is over takes them along.
        if (fire != hers.Fire)
        {
            End(hers.Figures, true);
            hers.Fire = fire;
        }
        if (fire is not null && Told(fire, now) is { } told)
            for (var i = 0; i < hers.Figures.Length; i++)
            {
                var figure = NightStars.Figures[i];
                if (!Lies(figure, numbers)) continue;
                (numbers[0], numbers[7]) = (figure.First(told.Far), told.Ended);
                if (!hers.Figures[i].IsNone) screen.Tell(hers.Figures[i], numbers);
                // Who sees her only when it is over sees nothing of it.
                else if (here && fire.Phase == DragonPhase.Sign) hers.Figures[i] = screen.Begin(NightStars.Figure, body, figure.On, default, hers.Size, hers.Count, numbers, null);
            }

        hers.Playing.RemoveAll(p => now >= p.Until);
        foreach (var (look, on, _) in hers.Playing)
            if (Lies(on, numbers)) screen.Tell(look, numbers);

        for (var i = 0; i < hers.Due.Count; i++)
        {
            var (look, on, seconds, until) = hers.Due[i];
            if (Lies(on, numbers)) Plays(look, on, on.First(0), seconds, numbers);
            else if (now <= until) continue;
            hers.Due.RemoveAt(i--);
        }

        // A star that twinkles: at night, or by day while she stands; not while her figures are lit.
        if ((hers.What & (NightSeen.Night | NightSeen.Still)) != 0 && fire is null && now >= hers.GlintAt)
        {
            var (figure, star, after) = NightStars.NextGlint(hers.Glinted, by);
            var on = NightStars.Figures[figure];
            if (Lies(on, numbers)) Plays(NightStars.Glint, on, on.First(star), GlintFor, numbers);
            hers.Glinted = (figure, hers.Glinted.Figure);
            hers.GlintAt = now + after * ((hers.What & NightSeen.Less) != 0 ? 2 : 1);
        }

        if ((hers.What & NightSeen.Shuts) != 0)
        {
            var thick = NightStars.Thick(hers.Way.Length());
            numbers.Fill(float.NaN);
            (numbers[0], numbers[1], numbers[2], numbers[3]) = (thick, hers.Way.X, hers.Way.Y, hers.Way.Z);
            for (var i = 0; here && i < hers.Wake.Length; i++)
            {
                var (on, at) = NightStars.WakeAt[i];
                if (!hers.Wake[i].IsNone) screen.Tell(hers.Wake[i], numbers);
                else if (thick > 0) hers.Wake[i] = screen.Begin(NightStars.Wake, body, on, at * hers.Size, hers.Size, hers.Count, numbers, null);
            }
        }
        // What is in the air goes out by itself.
        else End(hers.Wake, false);

        if (double.IsNaN(moon)) End(ref hers.Moon, true);
        else if (here)
        {
            numbers.Fill(float.NaN);
            numbers[0] = (float)moon;
            if (!hers.Moon.IsNone) screen.Tell(hers.Moon, numbers);
            else hers.Moon = screen.Begin(NightStars.Moon, body, NightStars.Seat, default, hers.Size, 1, numbers, MoonLasts - moon);
        }

        void Plays(string look, NightFigure on, float first, double seconds, Span<float> says)
        {
            (says[0], says[7]) = (first, 0);
            var playing = screen.Begin(look, body, on.On, default, hers.Size, 1, says, seconds);
            if (!playing.IsNone) hers.Playing.Add((playing, on, now + seconds));
        }
    }

    private void End(ref VfxHandle look, bool atOnce)
    {
        if (!look.IsNone) screen.End(look, atOnce);
        look = VfxHandle.None;
    }

    private void End(VfxHandle[] looks, bool atOnce)
    {
        for (var i = 0; i < looks.Length; i++) End(ref looks[i], atOnce);
    }

    /// <summary>What hangs on her for as long as something lasts: it begins anew in the next step in which that still goes on. The short ones end by themselves.</summary>
    private void LetsGo(Hers hers)
    {
        End(hers.Figures, true);
        End(hers.Wake, true);
        End(ref hers.Moon, true);
    }

    private void Drop(Hers hers)
    {
        LetsGo(hers);
        foreach (var (look, _, _) in hers.Playing) screen.End(look, true);
        hers.Playing.Clear();
        hers.Due.Clear();
    }

    /// <summary>Everything goes out at once.</summary>
    internal void End()
    {
        _words.Clear();
        _charges.Clear();
        foreach (var hers in _all.Values) Drop(hers);
        _all.Clear();
        _fires.Clear();
    }
}
