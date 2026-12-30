// SPDX-License-Identifier: MIT
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse that wears nothing (art/anim/bare_graph.py): its graph is that of the armoured one to the last state and number, and its clips are the same files. Only the sounds of leather and
/// plates are gone from their events. So a horse can be tamed, and change body and graph, in whatever state it is. The wild pegasus's graph has a wild
/// horse's day on top of a tame pegasus's looks (AnimationFilesTests), and its clips too are quiet.</summary>
public sealed class BareGraphTests
{
    private const string Dressed = "warhorse-moves", Bare = "warhorse-bare", Again = "run art/anim/turn_graph.py after the cook";
    private const string Movement = "keen::JointAnimation", Events = "keen::AnimationSequenceContainer", EventList = "keen::SequenceResource";
    private const uint Sound = 0x306db875, Effect = 0x08e653f0;
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WarHorse.csproj")) && Directory.Exists(Path.Combine(dir.FullName, "blocks")))
                return dir.FullName;
        return Environment.GetEnvironmentVariable("WARHORSE_REPO_ROOT") ?? throw new InvalidOperationException("Could not locate the WarHorse repository.");
    }

    private static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([Root, .. path]))).RootElement;
    private static byte[] Cooked(string file) => File.ReadAllBytes(Path.Combine(Root, "assets", file));

    private sealed record Served(Guid Id, string Type, string File);
    private static readonly Served[] Pack = [.. Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.GetProperty("kind").GetString() == "resource")
        .Select(e => new Served(e.GetProperty("guid").GetGuid(), e.GetProperty("type").GetString()!, e.TryGetProperty("file", out var f) ? f.GetString()! : ""))];
    private static readonly HashSet<Guid> Tack = [.. Read("assets", "cooked", "audio.json").GetProperty("cues").EnumerateObject().Where(c => c.Name.StartsWith("tack-", StringComparison.Ordinal)).Select(c => c.Value.GetProperty("guid").GetGuid())];

    /// <summary>One thing a clip sets off: a sound or an effect, when, where on the body, and how loud it counts.</summary>
    private sealed record Set(uint Type, long At, long For, string Slot, Guid What, uint Rest);

    /// <summary>What a clip sets off, out of the file the game reads. A list is a place, seen from where that is written, and a count.</summary>
    private static Set[] SetOff(Guid clip)
    {
        if (Pack.SingleOrDefault(p => p.Id == clip && p.Type == Events) is not { } holder) return [];
        var list = Cooked(Assert.Single(Pack, p => p.Id == new Guid(Cooked(holder.File).AsSpan(8, 16)) && p.Type == EventList).File);
        int Int(int at) => BinaryPrimitives.ReadInt32LittleEndian(list.AsSpan(at));
        return [.. Enumerable.Range(0, Int(4)).Select(i =>
        {
            var (entry, type) = (Int(0) + i * 12, BinaryPrimitives.ReadUInt32LittleEndian(list.AsSpan(Int(0) + i * 12)));
            var at = entry + 4 + Int(entry + 4);
            Assert.Contains(type, (uint[])[Sound, Effect]);
            return new Set(type, BinaryPrimitives.ReadInt64LittleEndian(list.AsSpan(at)), BinaryPrimitives.ReadInt64LittleEndian(list.AsSpan(at + 8)), Encoding.UTF8.GetString(list, at + 96 + Int(at + 96), Int(at + 100)),
                new Guid(list.AsSpan(at + 144, 16)), type == Sound ? BinaryPrimitives.ReadUInt32LittleEndian(list.AsSpan(at + 164)) : 0);
        })];
    }

    /// <summary>A clip with tack sounds -> its second id, under which it has none: the same file under both.</summary>
    private static Dictionary<Guid, Guid> Undressed(string animal = "warhorse")
    {
        var clips = Pack.Where(p => p.Type == Movement && p.File.StartsWith($"cooked/clip_{animal}.", StringComparison.Ordinal)).GroupBy(p => p.File).ToArray();
        Assert.All(clips, c => Assert.InRange(c.Count(), 1, 2));
        return clips.Where(c => c.Count() == 2).ToDictionary(c => c.Last().Id, c => c.First().Id);
    }

    [Fact]
    public void ItsBlockIsTheOtherOnesUnderAnotherName() =>
        Assert.Equal(Read("blocks", "animations.json").GetProperty("animations").GetProperty(Dressed).GetRawText(), Read("blocks", "bare.animations.json").GetProperty("animations").GetProperty(Bare).GetRawText());

    /// <summary>All that the code tells a graph, and all that Kiln knows of it: the states with their ids, the numbers, the timed states' starts, the slots.</summary>
    [Theory]
    [InlineData(""), InlineData(".warhorse-body")]
    public void EveryStateAndNumberHasTheSameId(string body)
    {
        var (dressed, bare) = (Read("assets", "graphs", $"{Dressed}{body}.graph.json"), Read("assets", "graphs", $"{Bare}{body}.graph.json"));
        Assert.Equal(dressed.EnumerateObject().Select(p => p.Name), bare.EnumerateObject().Select(p => p.Name));
        foreach (var of in dressed.EnumerateObject().Where(p => p.Name is not ("guid" or "feet")))
            Assert.True(of.Value.GetRawText() == bare.GetProperty(of.Name).GetRawText(), $"{of.Name}: {Again}");
        var states = bare.GetProperty("states");
        Assert.All(Mounts.Default.Moves.Select(move => move.Sequence).Concat(HorseClips.Ours.Values.Select(s => s.Name)).Concat(HorseClips.Timed.Select(c => c.Name)), s => Assert.True(states.TryGetProperty(s, out _), s));
        Assert.Contains($"0x{HorseTurns.Turn:x8}", bare.GetProperty("floatInputs").EnumerateArray().Select(n => n.GetString()));
        Assert.Contains($"0x{HorseSprings.Slope:x8}", bare.GetProperty("floatInputs").EnumerateArray().Select(n => n.GetString()));

        Assert.NotEqual(dressed.GetProperty("guid").GetGuid(), bare.GetProperty("guid").GetGuid());
        foreach (var (name, info) in new[] { (Dressed, dressed), (Bare, bare) })
            Assert.Equal(info.GetProperty("guid").GetGuid(), Assert.Single(Pack, p => p.File == $"graphs/graph_{name}{body}.bin").Id);
    }

    /// <summary>With the second ids of the clips and solver in place of the first, and their hashes, the one graph is the other, byte for byte: every fade, every speed, the hooves on the ground.</summary>
    [Theory]
    [InlineData(""), InlineData(".warhorse-body")]
    public void OnlyClipsAndSolverHaveNewIds(string body)
    {
        var (graph, bare, other) = (Cooked($"graphs/graph_{Dressed}{body}.bin"), Cooked($"graphs/graph_{Bare}{body}.bin"), Undressed());
        Assert.NotEmpty(other);
        Assert.All(other.Keys, clip => Assert.True(bare.AsSpan().IndexOf(clip.ToByteArray()) < 0, $"{body}: names a clip with tack sounds: {Again}"));
        foreach (var (clip, second) in other)
        {
            Assert.True(Put(graph, clip.ToByteArray(), second.ToByteArray()) > 0, $"{clip} is in no state");
            Put(graph, BitConverter.GetBytes(Hash(clip)), BitConverter.GetBytes(Hash(second)));
        }
        foreach (var part in new[] { "", ".f_toe_L", ".f_toe_R", ".r_toe_L", ".r_toe_R" })
        {
            byte[] Id(string name) => BitConverter.GetBytes(Encoding.UTF8.GetBytes($"kiln-warhorse.{name}.feet{part}").Aggregate(2166136261u, (hash, b) => (hash ^ b) * 16777619u));
            Assert.True(Put(graph, Id(Dressed), Id(Bare)) > 0, $"missing solver or chain {part}");
        }
        Served Settings(string name) => Assert.Single(Pack, p => p.File == $"cooked/feet_{name}.bin");
        Assert.Equal(Cooked(Settings(Dressed).File), Cooked(Settings(Bare).File));
        Assert.Equal(1, Put(graph, Settings(Dressed).Id.ToByteArray(), Settings(Bare).Id.ToByteArray()));
        Assert.True(graph.AsSpan().SequenceEqual(bare), Again);

        static int Put(byte[] into, byte[] old, byte[] now)
        {
            var count = 0;
            for (var at = 0; into.AsSpan(at).IndexOf(old) is >= 0 and var next; at += next + old.Length, count++) now.CopyTo(into, at + next);
            return count;
        }
        static uint Hash(Guid id) => id.ToByteArray().Aggregate(2166136261u, (hash, b) => (hash ^ b) * 16777619u);
    }

    /// <summary>A wild pegasus wears nothing either: no clip its graph names has a sound of leather or plates, and its wings, hooves and breath are heard as a tame one's.</summary>
    [Theory]
    [InlineData(""), InlineData(".pegasus-body")]
    public void AWildPegasusDoesNotJingle(string body)
    {
        var (graph, other) = (Cooked($"graphs/graph_pegasus-bare{body}.bin"), Undressed("pegasus"));
        Assert.True(other.Count > 50, $"{other.Count} clips with a second id: {Again}");
        var named = Pack.Where(p => p.Type == Movement && p.File.StartsWith("cooked/clip_pegasus.", StringComparison.Ordinal) && graph.AsSpan().IndexOf(p.Id.ToByteArray()) >= 0).ToArray();
        Assert.True(named.Length > 150, $"{named.Length} clips");
        Assert.All(named, c => Assert.True(!SetOff(c.Id).Any(s => Tack.Contains(s.What)), $"{c.File}: {Again}"));
        Assert.Equal(other.Values.Order(), named.Select(c => c.Id).Intersect(other.Values).Order());
        Assert.Equal(Read("assets", "graphs", $"pegasus-bare{body}.graph.json").GetProperty("guid").GetGuid(), Assert.Single(Pack, p => p.File == $"graphs/graph_pegasus-bare{body}.bin").Id);
    }

    [Theory]
    [InlineData("warhorse", 200, 1000), InlineData("pegasus", 150, 700)]
    public void ItsClipsSetOffTheSameWithoutLeatherAndPlates(string animal, int tack, int others)
    {
        Assert.Equal(5, Tack.Count);
        var (other, gone, stay) = (Undressed(animal), 0, 0);
        foreach (var clip in Pack.Where(p => p.Type == Movement && p.File.StartsWith($"cooked/clip_{animal}.", StringComparison.Ordinal)).DistinctBy(p => p.File).Select(p => p.File))
        {
            var id = Pack.Last(p => p.File == clip && p.Type == Movement).Id;
            var all = SetOff(id);
            if (!other.TryGetValue(id, out var second))
            {
                Assert.True(!all.Any(s => Tack.Contains(s.What)), $"{clip} has tack sounds and no second id: {Again}");
                continue;
            }
            var left = SetOff(second);
            Assert.Equal(all.Where(s => !Tack.Contains(s.What)), left);
            Assert.True(left.Length < all.Length && left.Length > 0, clip);
            (gone, stay) = (gone + all.Length - left.Length, stay + left.Length);
            // Whatever goes by the clip's id goes by the second too, out of the same file, but for the list of what it sets off.
            Assert.Equal(Pack.Where(p => p.Id == id && p.Type != Events).Select(p => (p.Type, p.File)), Pack.Where(p => p.Id == second && p.Type != Events).Select(p => (p.Type, p.File)));
        }
        Assert.True(gone > tack && stay > others, $"{gone} tack sounds gone, {stay} others stay");
    }

    /// <summary>What a tamed horse in plain tack has in place of the plates is heard as far as they are, and as many at a time.</summary>
    [Fact]
    public void InPlainTackEachSoundOfPlatesHasOneOfLeather()
    {
        var cues = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue").ToDictionary(s => s.GetProperty("name").GetString()!);
        string[] Takes(string cue) => [.. cues[cue].GetProperty("sounds").EnumerateArray().Select(t => t.GetString()!)];
        Assert.Equal(cues.Keys.Where(c => c.StartsWith("tack-", StringComparison.Ordinal) && !Takes(c).SequenceEqual(Takes("tack-walk"))).Order(), HorseSounds.InPlainTack.Keys.Order());
        foreach (var (plates, leather) in HorseSounds.InPlainTack)
        {
            Assert.Equal(Takes("tack-walk"), Takes(leather));
            Assert.Equal(cues[plates].GetProperty("positional").GetRawText(), cues[leather].GetProperty("positional").GetRawText());
            Assert.Equal(cues[plates].GetProperty("maxCount").GetInt32(), cues[leather].GetProperty("maxCount").GetInt32());
        }
    }
}
