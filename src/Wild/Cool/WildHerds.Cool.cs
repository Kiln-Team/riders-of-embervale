// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal interface ICoolHost : IPlayHost
{
    Den Den { get; }
    IDenGround GroundOfDen { get; }
    EntityId Body { get; }
    IHeatHost? Fire { get; }
    HorseRules Rules { get; }
    bool Dusk { get; }
    Task<bool> Pour(EntityId player);
    void Hiss(string cue, WorldPosition at, double volume) => Plays(cue);
    IDisposable? Mark(string key, WorldPosition at, Quaternion turn, double within, float brightness);
}

internal sealed partial class WildHerds
{
    private IHeatHost? DenFire => saddle.Fire;

    private sealed partial class Field : ICoolHost
    {
        public Den Den => horse.Den!;
        public IDenGround GroundOfDen => (IDenGround)game;
        public EntityId Body => horse.Body;
        public IHeatHost? Fire => herds.DenFire;
        public HorseRules Rules => game.Rules;
        public bool Dusk => game.Dusk;
        public void Hiss(string cue, WorldPosition at, double volume) => game.Hiss(horse.Body, cue, at, volume);
        public IDisposable? Mark(string key, WorldPosition at, Quaternion turn, double within, float brightness) =>
            game.Mark(key, at, turn, within, brightness);
        public Task<bool> Pour(EntityId player) => game.Pour(player, horse.Life.Cools!);
    }

    partial void CoolGuide(HerdHorse seen, uint who, ref WildGuide? guide)
    {
        if (seen.Ride?.Run is CoolRider rider && seen.Play?.Keeps == who) guide = rider.Guide;
    }

    // A remembered home can have changed. Never spawn one on the roof above its cave.
    private void AtDen(LiveHerd herd, HerdHorse horse, CoolLife life)
    {
        var site = herd.VisitSite ?? life.At(Flat.Of(herd.Home));
        if (site is null) { host.Book?.GiveUp(herd.Plan.Square); return; }
        var survey = horse.Survey ??= new DenSurvey(site, herd.Life, herd.Visits);
        var left = WildNumbers.LooksPerStep / 2;
        if (survey.Found is null)
        {
            switch (survey.Step(host, ref left))
            {
                case Probe.Later: return;
                case Probe.No:
                    if (!herd.Freed) host.Book?.GiveUp(herd.Plan.Square);
                    else _all.Remove(herd);
                    return;
            }
        }
        horse.Den = survey.Found!;
        var vent = horse.Den.Vent;
        if (Nearest(Flat.Of(vent)) < herd.Life.Needs) return;
        horse.Survey = null;
        _ = Make(herd, horse, vent, site.Yaw - site.Side * 90);
    }

    // Admin visit: a known face near them first, then the one they are looking at.
    private void VisitDen(Asked asked, CoolLife life, double seconds)
    {
        if ((asked.Waited += seconds) > WildNumbers.VisitWaits || host is not IDenGround world)
        {
            Ends(asked, null);
            return;
        }
        var here = Flat.Of(asked.From);
        asked.Candidates ??= new(life.Sites.Where(s => life.Home(s).To(here) <= WildNumbers.ComeWithin && Math.Abs(s.Foot.Y - asked.From.Y) <= life.Leaves)
            .OrderBy(s => life.Home(s).To(here)));
        var left = WildNumbers.LooksPerStep / 2;
        while (left > 0)
        {
            if (asked.Den is null)
            {
                if (!asked.Candidates.TryDequeue(out var site))
                {
                    if (asked.Spot >= s_visitWays.Length) { Ends(asked, null); return; }
                    var yaw = asked.Yaw + s_visitWays[asked.Spot];
                    var from = asked.From with { Y = asked.From.Y + life.Room };
                    var end = here.Along(yaw, life.Visible);
                    left--;
                    var (probe, wall, rock) = world.Rock(from, new(end.X, from.Y, end.Z));
                    if (probe == Probe.Later) return;
                    asked.Spot++;
                    if (probe != Probe.Yes || !life.Rocks.Contains(rock)) continue;
                    site = new(wall with { Y = asked.From.Y }, yaw + 180, 1, life.High + life.Room, 0, rock == life.Basalt);
                    asked.Candidates.Enqueue(site with { Side = -1 });
                }
                if (_all.Any(h => h.Life == asked.Life && Flat.Of(h.Home).To(life.Home(site)) < life.Back)) continue;
                asked.Den = new(site, asked.Life, visiting: true);
            }
            var result = asked.Den.Step(host, ref left);
            if (result == Probe.Later) return;
            if (asked.Den.Found is { } den && host.Shroud(den.Stone) != Probe.Yes)
            {
                Ends(asked, den.Stone);
                return;
            }
            asked.Den = null;
        }
    }
}
