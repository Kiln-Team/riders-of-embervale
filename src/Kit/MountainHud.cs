// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

[Flags]
internal enum MountainMoves : byte
{
    None = 0, Heat = 1, Trail = 2, Shield = 4, Draft = 8, Burning = 16, Protected = 32, Flight = 64, Strike = 128,
}

/// <summary>By number over the wire: 1 to 3 were said on a wall once.</summary>
internal enum MountainCue : byte { None, Vent = 4, Brake, Catch, Spring, PullOut, Dive }

/// <summary>Only the server knows what the rider can do here. Nothing is added to the wire for an ordinary ride.</summary>
internal readonly record struct MountainHud(MountainMoves Moves, byte Heat, MountainCue Cue, WorldPosition? Lip = null, bool NearVent = false)
{
    internal bool Has(MountainMoves flag) => (Moves & flag) != 0;

    internal static MountainHud Of(Ride ride, HorseRules rules)
    {
        var flight = ride.Flight;
        return Of(rules, ride.Heat, flight is { Up: true }, ride.Horse.Mount.Perches is not null,
            ride.Horse.Mount.Strikes is not null, flight?.LipMark, flight is { Perched: true }, flight is { Striking: true }, flight is { PullOut: true }, flight is { Catching: true });
    }

    /// <summary>On the first flight home the rider has the reins. Attacks need a saddle.</summary>
    internal static MountainHud JustWon(HorseRules rules, Flight flight) => flight.Up
        ? Of(rules, null, flying: true, catches: true, lip: flight.LipMark, perched: flight.Perched, catching: flight.Catching)
        : new(MountainMoves.Flight, 0, MountainCue.None);

    internal static MountainHud Of(HorseRules rules, HeatStore? store, bool flying = false, bool catches = false,
        bool strikes = false, WorldPosition? lip = null, bool perched = false, bool striking = false, bool pullOut = false, bool catching = false)
    {
        var moves = MountainMoves.None;
        var cue = MountainCue.None;
        var vent = false;
        byte heat = 0;
        if (store is not null && rules.StoredHeat)
        {
            heat = HorseHudMessage.Pack(store.Share);
            moves |= MountainMoves.Heat;
            if (rules.EmberTrail) moves |= MountainMoves.Trail;
            if (rules.HeatShield) moves |= MountainMoves.Shield;
            if (rules.RisingAirEnabled) moves |= MountainMoves.Draft;
            if (store.Trail) moves |= MountainMoves.Burning;
            if (store.ShieldLeft > 0) moves |= MountainMoves.Protected;
            vent = rules.RisingAirEnabled && store.NearVent;
            if (vent) cue = MountainCue.Vent;
        }
        if (flying && (catches || strikes))
        {
            moves |= MountainMoves.Flight;
            if (strikes && rules.DivingStrike && !catching && !perched && lip is null) moves |= MountainMoves.Strike;
            if (catches && rules.Perching) cue = perched ? MountainCue.Spring : lip is not null ? MountainCue.Catch : catching ? MountainCue.None : MountainCue.Brake;
            if (striking) cue = pullOut ? MountainCue.PullOut : MountainCue.Dive;
        }
        return new(moves, heat, cue, cue == MountainCue.Catch ? lip : null, vent);
    }

    internal void Encode(NetWriter w)
    {
        if (this == default) return;
        var marks = (Lip is null ? 0 : 1) | (NearVent ? 2 : 0);
        w.Byte((byte)Moves).Byte(Heat).Byte((byte)Cue).Byte((byte)marks);
        if (Lip is { } at) w.Position(at);
    }

    internal static MountainHud Decode(ref NetReader r)
    {
        if (r.Remaining < 4) return default;
        var moves = (MountainMoves)r.Byte();
        var heat = r.Byte();
        var cue = (MountainCue)r.Byte();
        var marks = r.Byte();
        return new(moves, heat, cue, (marks & 1) != 0 ? r.Position3() : null, (marks & 2) != 0);
    }
}

/// <summary>A single instruction, and up to two arrows pointing at places in the world. Use the player's bindings when known.</summary>
internal static class MountainHints
{
    /// <summary>The braking reminder fades after takeoff. A live catch or strike still needs the rider's attention.</summary>
    internal static bool Show(MountainCue cue, bool tips, long ageMs) => cue switch
    {
        MountainCue.None => false,
        MountainCue.Brake => tips && ageMs < 5000,
        MountainCue.Spring => tips,
        _ => true,
    };

    internal static string? Key(MountainCue cue) => cue switch
    {
        MountainCue.Vent => "ride/vent",
        MountainCue.Brake => "ride/catch-lip",
        MountainCue.Catch => "ride/catching",
        MountainCue.Spring => "ride/spring",
        MountainCue.PullOut => "ride/pull-out",
        MountainCue.Dive => "ride/striking",
        _ => null,
    };

    internal static string Guide(KeyLearner keys, string key) => key == "wild/nest-flare" ? Brake(keys, key) : Texts.Local(key);

    private static string Brake(KeyLearner keys, string key) => Texts.Local(key,
        RideKeyNames.Of(keys, RideAction.Sprint) ?? Texts.Local("key/sprint"),
        RideKeyNames.Of(keys, RideAction.Back) ?? Texts.Local("key/backwards"));

    internal static string Line(KeyLearner keys, MountainCue cue)
    {
        if (Key(cue) is not { } key) return "";
        string Button(RideAction action, string otherwise) => RideKeyNames.Of(keys, action) ?? Texts.Local(otherwise);
        return cue switch
        {
            MountainCue.Brake => Brake(keys, key),
            MountainCue.Spring => Texts.Local(key, Button(RideAction.Jump, "key/jump"), Button(RideAction.Forward, "key/forwards"), Button(RideAction.Sneak, "key/sneak-only")),
            _ => Texts.Local(key),
        };
    }

    private static readonly Color Ink = Color.FromRgba(0xffedbf_ff);
    internal static void Draw(UiDraw ui, WildPen pen, string words, WorldPosition? first, WorldPosition? second = null)
    {
        if (ui.Height <= 0 || ui.Width <= 0) return;
        var unit = ui.Height / 1080f;
        var wide = ui.Width / unit;
        pen.On(ui, 0, 0, unit);
        pen.Alpha = 1;
        var size = 21f;
        var width = pen.WidthOf(words, size, true);
        if (width > wide - 70)
        {
            size *= Math.Max(0.5f, (wide - 70) / width);
            width = pen.WidthOf(words, size, true);
        }
        var left = (wide - width) / 2;
        pen.Torn(new(left - 22, 141, width + 44, 38));
        pen.Say(words, left, 160 - size * 0.62f, size, true, Ink);
        if (first is null && second is null) return;
        var eye = Render.Camera;
        if (!eye.Valid) return;
        Arrow(first, Ink);
        Arrow(second, Color.FromRgba(0x98dcff_ff));

        void Arrow(WorldPosition? at, Color tint)
        {
            if (at is not { } point) return;
            var (tip, way) = DownSigns.On(eye, point, wide);
            var box = SignDrawn.ArrowAt(tip, way);
            pen.Picture(WildHudPainter.ArrowOf(way), box, tint);
        }
    }
}
