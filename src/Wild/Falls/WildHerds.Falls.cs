// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// Whom an animal has thrown on their back (KnockDown).
internal sealed partial class WildHerds
{
    /// <summary>A blow that hit them, and of whose ground the game couldn't say yet whether there is room to fall.</summary>
    private readonly record struct Falling(uint Id, HerdHorse Horse, KnockDown How, WorldPosition Stands, double Yaw, double Ago, double Waited);

    /// <summary>Metres from their place in the picture, and degrees.</summary>
    private const double StandsRight = 0.15, FacesRight = 2;
    /// <summary>Metres to their place in the picture that somebody who falls the way they run is left to go by themselves.</summary>
    private const double GoesByThemselves = 1;

    private readonly Dictionary<EntityId, (uint Id, Fallen Fall)> _fallen = [];
    private readonly Dictionary<EntityId, Falling> _falling = [];

    /// <summary>They are thrown down. No: there is no room for it, or it can't be shown, and they stay on their feet. Later: the game can't say it in this step, and they fall in one of the next.</summary>
    /// <param name="stands">Where they stand in the animal's picture: a step from where they are at the most.</param>
    /// <param name="yaw">The way they face in it, in degrees.</param>
    /// <param name="ago">Seconds since the blow.</param>
    private Probe Knocks(HerdHorse horse, WildVisitor who, KnockDown how, WorldPosition stands, double yaw, double ago)
    {
        _falling.Remove(who.Entity);
        return Surely(who.Entity, () => Falls(who, new(who.Id, horse, how, stands, yaw, ago, 0)), Probe.No);
    }

    private Probe Falls(in WildVisitor who, in Falling now)
    {
        var (_, horse, how, stands, yaw, ago, _) = now;
        var (room, at) = LiesAt(who.At, stands, how.Ahead ? yaw : yaw + 180, how.Room);
        if (room == Probe.Later) _falling[who.Entity] = now;
        if (room != Probe.Yes) return room;
        if (_fallen.Remove(who.Entity, out var before)) SaddleCoordinator.Quietly(before.Fall.Dispose);
        if (Fallen.Begin(host, saddle, who.Entity, horse.Mount.Rider, how, ago) is not { } fallen) return Probe.No;
        _fallen[who.Entity] = (who.Id, fallen);
        // Whoever is struck from behind runs on for a moment by themselves, before its paws, and stops: put to that place in one step they would hop out from under them.
        if (how.Ahead && Flat.Of(who.At).To(Flat.Of(at)) <= GoesByThemselves) at = who.At;
        // Who stands right and faces it right stays as they are: a push to the same place would be seen all the same.
        if (Flat.Of(who.At).To(Flat.Of(at)) > StandsRight || who.Faces is not { } faces || Math.Abs(Handling.Off(faces, yaw)) > FacesRight) host.Puts(who.Entity, at, yaw);
        return Probe.Yes;
    }

    /// <summary>The ground they come to stand on, if there is even ground too where they fall. Later: the game can't say in this step.</summary>
    /// <param name="falls">The way they fall, in degrees.</param>
    private (Probe Room, WorldPosition At) LiesAt(WorldPosition from, WorldPosition stands, double falls, double room)
    {
        var (found, at) = On(Flat.Of(stands), from.Y, 2 * WildNumbers.LiesEven);
        if (found != Probe.Yes) return (found, default);
        if (host.Water(at)) return (Probe.No, default);
        if (Flat.Of(from).To(Flat.Of(at)) > 0.1 && host.AwaitsClear(Over(from), Over(at)) is not Probe.Yes and var way) return (way, default);
        var end = at;
        foreach (var share in (double[])[0.5, 1])
        {
            var (behind, there) = On(Flat.Of(at).Along(falls, room * share), at.Y, WildNumbers.LiesEven);
            if (behind != Probe.Yes) return (behind, default);
            end = there;
        }
        return (host.AwaitsClear(Over(at), Over(end)), at);

        (Probe Found, WorldPosition At) On(Flat place, double height, double within)
        {
            var (found, ground) = host.Awaits(new(place.X, height + within, place.Z), 2 * within);
            return (found == Probe.Yes && Math.Abs(ground.Y - height) > within ? Probe.No : found, ground);
        }

        static WorldPosition Over(WorldPosition feet) => feet with { Y = feet.Y + WildNumbers.LiesHigh };
    }

    private void Rise(double seconds)
    {
        // The herd's last look may precede the blow. A player slot may already belong to someone else.
        WildVisitor? OnFoot(EntityId player, uint id)
        {
            foreach (var who in Now())
                if (who.Entity == player && who.Id == id && who.Up && !who.Away) return who;
            return null;
        }

        // A fall begun below already includes this step in its age.
        foreach (var (player, (id, fallen)) in _fallen.ToArray())
        {
            if (Surely(player, () => fallen.Step(seconds, OnFoot(player, id) is not null))) continue;
            _fallen.Remove(player);
            SaddleCoordinator.Quietly(fallen.Dispose);
        }
        foreach (var (player, falling) in _falling.ToArray())
        {
            _falling.Remove(player);
            var now = falling with { Ago = falling.Ago + seconds, Waited = falling.Waited + seconds };
            // No pulling somebody back to the place of an old blow if they have left it meanwhile.
            if (now.Waited <= WildNumbers.FallsWithin) Surely(player, () => OnFoot(player, now.Id) is { } who && who.At.DistanceTo(now.Stands) <= now.How.Room && Falls(who, now) == Probe.Yes);
        }
    }

    /// <summary>What goes wrong with one who lies there, or feeds, ends that for them: they get their feet and keys back. It must not come again in every step, for after five of those Kiln switches the whole mod off.</summary>
    /// <returns>False, or the given answer, when it went wrong.</returns>
    private T Surely<T>(EntityId player, Func<T> goesOn, T failed = default) where T : struct
    {
        try { return goesOn(); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            host.Warn($"Something went wrong with {player} at a wild animal's: {e}");
            return failed;
        }
    }

    private void AllRise()
    {
        foreach (var (_, fallen) in _fallen.Values) SaddleCoordinator.Quietly(fallen.Dispose);
        _fallen.Clear();
        _falling.Clear();
    }
}
