// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary><c>handling.water.brakes</c>: what the water takes off one that swims, by its speed: so many m/s² always, and so many more for the square of its speed. Hard while it is fast,
/// and soft at the end: a push that is the same at every speed looks like ice.</summary>
internal readonly record struct WaterBrakes(double Always, double Squared)
{
    /// <summary>Seconds until the water has all of its hold once nobody swims on: at once, the rider's head would jerk.</summary>
    internal const double ComesIn = 0.2;

    internal double At(double speed) => Always + Squared * speed * speed;

    internal static WaterBrakes Read(MountPart water)
    {
        var both = water.Numbers("brakes", 2);
        return both[0] > 0 && both[1] >= 0 ? new(both[0], both[1]) : throw water.Wrong("brakes", "has to be what the water always takes, over 0, and what it takes for the square of the speed");
    }
}

/// <summary>
/// <c>handling.water.strokes</c>: with each push of a tail or a flipper it goes faster than its pace, and slower in between. For each clip it swims with: the share of its pace that is
/// (<c>share</c>), how many pushes the clip holds, all as far apart (<c>pushes</c>), and from where to where the first of them goes, in shares of the clip (<c>push</c>). It is read off the
/// clip's own position and no clock beside it, so it can't get out of step with what is seen. On average it goes exactly its pace. With a share of 0 it goes evenly, and only the water shows
/// its pushes (<see cref="Push"/>).
/// </summary>
internal sealed class Strokes
{
    /// <summary>Seconds until it swims with whole strokes, and until nothing is left of them once nobody asks it on.</summary>
    internal const double ComeIn = 0.3;

    private readonly (uint State, double Seconds, double Share, int Pushes, double From, double Lasts)[] _clips;

    private Strokes((uint, double, double, int, double, double)[] clips) => _clips = clips;

    internal static Strokes? Read(MountPart water, MountPart seconds)
    {
        if (water.Find("strokes") is not { } strokes) return null;
        List<(uint, double, double, int, double, double)> clips = [];
        foreach (var name in strokes.Names.Where(strokes.Has))
        {
            var clip = strokes[name];
            if (!seconds.Has(name)) throw strokes.Wrong(name, "is no clip that made.seconds has");
            var (share, pushes, push) = (clip.Number("share"), clip.Whole("pushes"), clip.Numbers("push", 2));
            if (share is < 0 or > 0.5) throw clip.Wrong("share", "has to be from 0 to a half");
            if (pushes < 1) throw clip.Wrong("pushes", "has to be at least 1");
            if (push[0] < 0 || push[1] <= push[0] || (push[1] - push[0]) * pushes >= 1) throw clip.Wrong("push", "has to begin and end within the time from one push to the next");
            clips.Add((StateOf(name), seconds.Number(name), share, pushes, push[0], (push[1] - push[0]) * pushes));
        }
        return new([.. clips]);
    }

    private static uint StateOf(string clip) => clip == HorseClips.NameOf(Legs.Swim) ? HorseClips.IdOf(Legs.Swim) : PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", clip));

    /// <summary>The share of its pace that it is faster now, below 0 slower.</summary>
    /// <param name="state">What its body shows.</param>
    /// <param name="seconds">For how long it has.</param>
    internal double At(uint state, double seconds)
    {
        foreach (var clip in _clips)
            if (clip.State == state && double.IsFinite(seconds))
            {
                var beat = (seconds / clip.Seconds - clip.From) * clip.Pushes;
                beat -= Math.Floor(beat);
                // Through the push it gains, through the rest it loses: both without an edge, and as much of one as of the other.
                return clip.Share * (beat < clip.Lasts ? -Math.Cos(Math.PI * beat / clip.Lasts) : Math.Cos(Math.PI * (beat - clip.Lasts) / (1 - clip.Lasts)));
            }
        return 0;
    }

    /// <summary>How hard it pushes the water now, for what is seen of it (<see cref="SwimWater"/>): 0 between two pushes, up to 1 in the middle of one, and below 0 for every other one, beginning
    /// with the first: the left's.</summary>
    internal double Push(uint state, double seconds)
    {
        foreach (var clip in _clips)
            if (clip.State == state && double.IsFinite(seconds))
            {
                var beat = (seconds / clip.Seconds - clip.From) * clip.Pushes;
                var push = Math.Floor(beat);
                beat -= push;
                return beat >= clip.Lasts ? 0 : Math.Sin(Math.PI * beat / clip.Lasts) * (push % 2 == 0 ? -1 : 1);
            }
        return 0;
    }
}
