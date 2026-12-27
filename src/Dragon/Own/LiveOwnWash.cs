// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the dragons who fly low stir up, in the running game: from the server, for everybody near by.</summary>
/// <param name="tar">Whether the ground at a place is tar.</param>
/// <param name="bares">As in <see cref="OwnWash"/>.</param>
internal sealed class LiveOwnWash(Logger log, Func<WorldPosition, bool> tar, bool bares = true)
{
    /// <summary>Metres within which it is seen and heard; and after so many seconds without a word of her she isn't in the air any more.</summary>
    internal const float Seen = 300;
    private const double Silent = 0.5;
    /// <summary>How deep under the water one looks for its bed, metres: as deep as <see cref="Waters.Over(WorldPosition)"/> can tell.</summary>
    internal const double Deepest = 96;

    private readonly Dictionary<EntityId, One> _all = [];
    private readonly HashSet<string> _said = [];
    private readonly LiveDust _dust = new(log);
    private readonly Func<WorldPosition, bool> _tar = tar;
    private double _clock;

    internal void Step(EntityId dragon, in OwnOver now)
    {
        if (!_all.TryGetValue(dragon, out var one)) _all[dragon] = one = new(this, dragon, bares);
        (one.At, one.Feet) = (_clock, now.Feet);
        one.Wash.Step(now);
        one.Size = now.Size;
        one.Under.Step(now);
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        foreach (var (dragon, one) in _all)
            if (_clock - one.At > Silent)
            {
                one.Ends();
                _all.Remove(dragon);
            }
    }

    internal void Forget()
    {
        foreach (var one in _all.Values) one.Ends();
        _all.Clear();
        _said.Clear();
    }

    private void Say(string what)
    {
        if (_said.Add(what)) log.Info($"What a dragon stirs up as she flies low: {what}");
    }

    private sealed class One : IOwnWashStage
    {
        internal readonly OwnWash Wash;
        internal readonly WaterUnder Under;
        internal double Size = 1, At, BlewAt = double.NegativeInfinity;
        internal WorldPosition Feet;
        private readonly LiveOwnWash _all;
        private readonly EntityId _dragon;
        private SoundHandle _ground = SoundHandle.None, _water = SoundHandle.None;

        internal One(LiveOwnWash all, EntityId dragon, bool bares)
        {
            (_all, _dragon, Wash) = (all, dragon, new OwnWash(this, static () => HorseEffects.Amount(), bares));
            Under = new((from, down) => Looks(from, down) is (GroundKind.Water, { } y, >= WaterUnder.Deep) ? y : null, y => WatersUnder.Tell(Feet, new(_dragon, y, (float)Size)));
        }

        internal void Ends()
        {
            Wash.Ends();
            Under.Ends();
        }

        public (GroundKind Kind, double? Y) Below(WorldPosition from, double down)
        {
            var (kind, y, _) = Looks(from, down);
            return (kind, y);
        }

        /// <summary>And how deep the water is that lies there.</summary>
        private (GroundKind Kind, double? Y, double Deep) Looks(WorldPosition from, double down)
        {
            // The bed of a lake lies far below what she flies over.
            var (kind, bed) = _all._dust.Below(from, Math.Min(down + Deepest, Queries.MaxRayLength - 1));
            if (bed is not { } y) return (kind, null, 0);
            var deep = Waters.Over(new(from.X, y + 0.05, from.Z));
            if (deep > 0.15) (kind, y) = (GroundKind.Water, y + deep);
            // Tar is too heavy for her wind.
            else if (_all._tar(new(from.X, y, from.Z))) return (kind, null, 0);
            return (kind, from.Y - y > down ? null : y, deep);
        }

        public void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count, in WashWords words)
        {
            try
            {
                if (!Vfx.Available) return;
                BlewAt = _all._clock;
                count *= OwnWash.SharedBy(Feet, _all._all.Values.Where(o => o != this && _all._clock - o.BlewAt < Silent).Select(static o => o.Feet));
                var said = new VfxParams().Set("color", tint).Set("size", (float)size).Set("count", (float)count);
                var i = 0;
                foreach (var word in words.All) said.Set($"number{i++}", word);
                _ = Vfx.PlayAt(HorseLooks.Id(effect.Look), at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yawDegrees * Math.PI / 180)), parameters: said, lifetime: TimeSpan.FromSeconds(effect.Lasts), radius: Seen);
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { _all.Say($"it isn't shown: {e.Message}"); }
        }

        public void Bends(WorldPosition at, double hard)
        {
            try { DragonShows.Tell(new DragonFeltWord(DragonDoes.Winds, DragonPhase.Now, _dragon, at, Vector3.Zero, (float)hard, DragonFeel.Size((float)(DragonNumbers.MadeAt * Size)))); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { _all.Say($"the grass doesn't bend: {e.Message}"); }
        }

        public void Sounds(double ground, double water)
        {
            Turns(ref _ground, DragonKinds.LowGround, ground);
            Turns(ref _water, DragonKinds.LowWater, water);
        }

        private void Turns(ref SoundHandle loop, DragonCue cue, double loud)
        {
            try
            {
                var volume = (float)loud * HorseSounds.Volume();
                if (loop == SoundHandle.None && volume > 0 && Sound.Available) loop = Sound.PlayLoopOn(cue.Id, _dragon, volume, (float)cue.Reach);
                else if (loop != SoundHandle.None && volume > 0) Sound.SetVolume(loop, volume, TimeSpan.FromSeconds(0.3));
                else if (loop != SoundHandle.None)
                {
                    Sound.Stop(loop, TimeSpan.FromSeconds(1));
                    loop = SoundHandle.None;
                }
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
            {
                loop = SoundHandle.None;
                _all.Say($"{cue.Cue} isn't heard: {e.Message}");
            }
        }
    }
}
