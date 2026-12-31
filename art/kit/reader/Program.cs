// SPDX-License-Identifier: MIT
// trial.py supplies the two unpacked archives after each has been cooked.
using System.Text.Json;
using WarHorse;

var root = args[0];
string PathIn(string name) => Path.Combine(root, name);
var manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllBytes(PathIn("kiln.mod.json")))!;
string Field(string name) => manifest[name].GetString()!;
var source = new PackFiles(Field("id"), Field("name"), Field("version"),
    name => File.Exists(PathIn(name)), name => File.ReadAllBytes(PathIn(name)));
var clips = source.Json<JsonElement>("assets/cooked/clips.json").GetProperty("clips")
    .EnumerateObject().Select(p => p.Value.GetProperty("guid").GetString()!).ToHashSet();
var original = Mounts.All;
var baseline = RiderRoom.States.SelectMany(s => s.Seats).Select(s => s.Clip).ToHashSet();
var index = MountPack.Read(source) ?? throw new InvalidDataException("Missing riders.json");
foreach (var pass in new[] { "first load", "reinstall" })
{
    using var installed = Mounts.Install([source], line => throw new InvalidDataException(line));
    if (Mounts.All.Count != original.Count + index.Mounts.Length ||
        index.Mounts.Any(k => Mounts.Find(k)?.ModId != source.Id) ||
        index.Sounds.Any(key => Mounts.SoundOwner(key) != source.Id) ||
        index.Effects.Any(key => Mounts.EffectOwner(key) != source.Id))
        throw new InvalidDataException("The pack did not register its animals, effects and sounds");
    var states = RiderRoom.States;
    foreach (var state in states) _ = RiderRoom.Pose(state);
    var added = states.SelectMany(s => s.Seats).Where(s => !baseline.Contains(s.Clip)).ToList();
    var missing = added.Where(s => !clips.Contains(s.Clip)).Select(s => s.Full).ToArray();
    if (missing.Length != 0) throw new InvalidDataException("Missing cooked rider clips: " + string.Join(", ", missing));
    var shared = states.Select(s => s.Name).ToArray();
    string[] all = [.. RiderPose.Clips.Select(c => RiderClips.StateFor(c.Name)),
                    .. WildPoses.All.Select(RiderClips.StateFor).Except(shared),
                    .. SaddleAim.States.Concat(SaddleFight.States).Where(s => s.State.Like.StartsWith("SM_Main/")).Select(s => s.State.Name),
                    .. HarpoonPoses.All.Select(RiderClips.StateFor), .. shared];
    if (all.Length > RiderRoom.WithPacks || all.Distinct().Count() != all.Length)
        throw new InvalidDataException("Too many or duplicate player animation states");
    Console.WriteLine($"{pass}: {Mounts.All.Count} mounts, {added.Count} new rider clips, {all.Length} player states ({shared.Length} shared)");
}
if (Mounts.All != original || index.Mounts.Any(k => Mounts.Find(k) != null))
    throw new InvalidDataException("Pack mounts stayed visible after removal");
