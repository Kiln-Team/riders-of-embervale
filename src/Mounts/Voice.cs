// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What is heard of an animal that no clip of its can know.</summary>
internal enum Call
{
    // ---- its voice: it says one thing at a time
    /// <summary>Its owner called it, and it comes.</summary>
    Answers,
    /// <summary>A word for somebody it knows.</summary>
    Greets,
    /// <summary>A wild one trusts somebody.</summary>
    Trusts,
    /// <summary>A wild one gives the herd the word to run.</summary>
    Flees,
    /// <summary>A wild one that hunts, once before its first leap at somebody: they hear where it is.</summary>
    Warns,
    /// <summary>It is content, and sits with whoever fed it. One lasts as long as its file says; whoever has it purr on says it again after that.</summary>
    Purrs,
    /// <summary>It hides, nobody finds it, and it can't keep quiet.</summary>
    Chuckles,
    /// <summary>It is out of breath.</summary>
    Blows,
    Snorts,
    // ---- its body
    /// <summary>Its feet meet the ground after a flight or a crash.</summary>
    Lands,
    /// <summary>One that fights is about to strike with its sting: whoever stands before it hears it come.</summary>
    Stings,
    /// <summary>A blow of its feet lands on somebody.</summary>
    Hits,
    /// <summary>It runs somebody down, or into something.</summary>
    Tramples,
    /// <summary>It goes under water, its rider with it.</summary>
    Dives,
    /// <summary>It is up again after a dive.</summary>
    Surfaces,
    // ---- its saddle
    Stirrup, Shifts, Mounted, Dismounted,
}

/// <summary>What is heard where it hides: as it dives in, with each twitch of its tail, and as it comes out.</summary>
internal sealed record ThicketSounds(string Dives, string Stirs, string ComesOut);

/// <summary>Which cue of ours that is for one animal, and what the sounds on its clips mean. A name in its file that says <c>false</c>, or isn't there, is silence.</summary>
internal sealed class Voice
{
    private readonly string?[] _cues = new string?[Enum.GetValues<Call>().Length];
    private readonly double[] _seconds = new double[Enum.GetValues<Call>().Length];

    /// <summary>Its voice, and how many seconds each call lasts at most. It has one voice: an answer waits for the end of a greeting, and a greeting that would fall into another call is left out.</summary>
    internal IReadOnlyDictionary<string, double> Lasts { get; }
    /// <summary>Each foot has a sound of its own, where it comes down.</summary>
    internal IReadOnlyDictionary<string, HorseGait> Steps { get; }
    /// <summary>A beat of its wings. The feathers are a second sound at the same time, and no second beat.</summary>
    internal IReadOnlyList<string> Beats { get; }
    /// <summary>What else a cue on one of its clips says of it.</summary>
    internal IReadOnlyDictionary<string, ArmorMoment> Tells { get; }
    /// <summary>For one that hides: the sounds by what its thicket is made of. Its coats share their clips, so no clip can know that.</summary>
    internal IReadOnlyDictionary<string, ThicketSounds> Thickets { get; }

    internal Voice(MountPart mount)
    {
        var sounds = mount["sounds"];
        Dictionary<string, double> lasts = new(StringComparer.Ordinal);
        foreach (var call in Enum.GetValues<Call>())
        {
            var name = call.ToString().ToLowerInvariant();
            if (!sounds.Has(name)) continue;
            if (call > Call.Snorts)
            {
                _cues[(int)call] = sounds.Text(name);
                continue;
            }
            var said = sounds[name];
            var (cue, seconds) = (said.Text("cue"), said.Number("seconds"));
            (_cues[(int)call], _seconds[(int)call], lasts[cue]) = (cue, seconds, seconds);
        }
        Lasts = lasts;
        var clips = sounds.Find("on_clips");
        Steps = Meanings<HorseGait>(clips?.Find("steps"));
        Tells = Meanings<ArmorMoment>(clips?.Find("tells"));
        Beats = clips is not null && clips.Has("beats") ? clips.Words("beats") : [];
        var thickets = sounds.Find("thickets");
        Thickets = thickets is null ? new Dictionary<string, ThicketSounds>(StringComparer.Ordinal)
            : thickets.Names.Where(thickets.Has).ToDictionary(name => name, name => new ThicketSounds(thickets[name].Text("dives"), thickets[name].Text("stirs"), thickets[name].Text("comes_out")), StringComparer.Ordinal);
    }

    private static Dictionary<string, T> Meanings<T>(MountPart? part) where T : struct, Enum =>
        part is null ? [] : part.Names.Where(part.Has).ToDictionary(name => name, part.Word<T>, StringComparer.Ordinal);

    internal string? CueOf(Call call) => _cues[(int)call];
    /// <summary>For so long its voice is busy with it; 0 for what isn't its voice.</summary>
    internal double SecondsOf(Call call) => _seconds[(int)call];
}
