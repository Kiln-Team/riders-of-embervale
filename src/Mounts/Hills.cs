// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How hills change an animal's speed, push, breath and downhill momentum (mounts/KEY.json, handling.hills).</summary>
internal sealed class Hills
{
    /// <summary>Share of top speed lost galloping up a 30-degree slope, and the steepest share ever lost uphill.</summary>
    internal double Up30Loss { get; }
    internal double UpMaxLoss { get; }
    /// <summary>Share of acceleration lost setting off and pushing up a 30-degree slope.</summary>
    internal double UpPushLoss { get; }
    /// <summary>Extra share of gallop breath drained at +30 degrees (e.g. 0.75 = 1.75x drain).</summary>
    internal double UphillBreath { get; }
    /// <summary>Extra share over top speed gained running downhill.</summary>
    internal double DownGain { get; }
    /// <summary>Seconds for downhill momentum to build up and to bleed out softly on the flat.</summary>
    internal double BoostBuild { get; }
    internal double BoostFade { get; }
    /// <summary>Downhill degrees where the animal begins to brace itself, and the share of top speed braced off at the steepest.</summary>
    internal double BraceFrom { get; }
    internal double BraceLoss { get; }

    internal Hills(MountPart mount)
    {
        var hills = mount["handling"]["hills"];
        (Up30Loss, UpMaxLoss) = (Share(hills, "up_30_loss"), Share(hills, "up_max_loss"));
        if (UpMaxLoss < Up30Loss) throw hills.Wrong("up_max_loss", "can't be below up_30_loss");
        UpPushLoss = Share(hills, "up_push_loss");
        UphillBreath = NotBelowZero(hills, "uphill_breath");
        DownGain = Share(hills, "down_gain");
        (BoostBuild, BoostFade) = (Positive(hills, "boost_build"), Positive(hills, "boost_fade"));
        BraceFrom = hills.Number("brace_from");
        if (BraceFrom is <= 10 or >= 60) throw hills.Wrong("brace_from", "has to be between 10 and 60 degrees");
        BraceLoss = Share(hills, "brace_loss");
    }

    private static double Share(MountPart part, string name) => part.Number(name) is >= 0 and <= 0.9 and var v ? v : throw part.Wrong(name, "has to be from 0 to 0.9");
    private static double Positive(MountPart part, string name) => part.Number(name) is > 0 and var v ? v : throw part.Wrong(name, "has to be above 0");
    private static double NotBelowZero(MountPart part, string name) => part.Number(name) is >= 0 and var v ? v : throw part.Wrong(name, "can't be below 0");
}

/// <summary>How an animal helps find its line over low ledges, shoulder obstacles and cliffs (mounts/KEY.json, handling.path).</summary>
internal sealed class Pathing
{
    /// <summary>Tallest ledge (metres) the animal will auto-hop over.</summary>
    internal double HopMax { get; }
    /// <summary>Maximum absolute steering nudge (degrees) around a small shoulder obstacle.</summary>
    internal double MaxNudgeDeg { get; }
    /// <summary>Drop depth (metres) treated as a cliff edge to brake before.</summary>
    internal double CliffDrop { get; }

    internal Pathing(MountPart mount)
    {
        var path = mount["handling"]["path"];
        HopMax = path.Number("hop_max");
        if (HopMax is <= 0.5 or > 2.5) throw path.Wrong("hop_max", "has to be between 0.5 and 2.5 metres");
        MaxNudgeDeg = path.Number("max_nudge_deg");
        if (MaxNudgeDeg is < 0 or > 5) throw path.Wrong("max_nudge_deg", "has to be from 0 to 5 degrees");
        CliffDrop = path.Number("cliff_drop");
        if (CliffDrop is < 1.5 or > 20) throw path.Wrong("cliff_drop", "has to be between 1.5 and 20 metres");
    }
}
