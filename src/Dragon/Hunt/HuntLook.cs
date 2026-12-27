// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;

namespace WarHorse;

/// <summary>The shapes one bumps into on a thing of the game, as its template has them, and the box around them where the thing stands.</summary>
internal sealed class SolidShapes
{
    /// <summary>From the thing's own place; a ball, or a rod with round ends that runs so far along its own up, or a box.</summary>
    private readonly record struct Shape(Vector3 Off, Quaternion Turned, Vector3 Half, float Radius, float Long);

    private readonly List<Shape> _shapes = [];
    internal bool Any => _shapes.Count > 0;

    /// <summary>Out of the game's own data (<c>ColliderResourceComponent</c>). What isn't switched on doesn't count, and neither does what one walks through and can only pick up, cut or see: ferns, mushrooms, twigs.
    /// Whatever doesn't say what it is for counts.</summary>
    internal static SolidShapes Of(JsonNode? component)
    {
        SolidShapes all = new();
        static float Number(JsonNode? of) => (float?)of ?? 0;
        static Vector3 Three(JsonNode? of) => new(Number(of?["x"]), Number(of?["y"]), Number(of?["z"]));
        foreach (var mode in component?["value"]?["colliders"] as JsonArray ?? [])
            foreach (var one in mode?["dataArray"] as JsonArray ?? [])
            {
                if (one is null || (bool?)one["enabled"] != true || one["shape"] is not { } shape || !Stops(one["flags"]?["isA"])) continue;
                Quaternion turned = new(Three(one["orientation"]), Number(one["orientation"]?["w"]));
                turned = turned.LengthSquared() < 1e-6f ? Quaternion.Identity : Quaternion.Normalize(turned);
                all._shapes.Add((string?)one["$type"] switch
                {
                    "BoxColliderData" => new(Three(one["offset"]), turned, Vector3.Abs(Three(shape["halfSize"])), 0, 0),
                    // A ball's radius is the only thing it has, and stands there without a name.
                    "SphereColliderData" => new(Three(one["offset"]), turned, default, Number(shape is JsonValue ? shape : shape["radius"]), 0),
                    _ => new(Three(one["offset"]), turned, default, Number(shape["radius"]), Number(shape["length"])),
                });
            }
        return all;
    }

    /// <summary>Kiln writes what a shape is for as words, <c>Solid,Walkable,Combat</c>. A number or a list of them would be another Kiln's way.</summary>
    private static bool Stops(JsonNode? isA) => isA switch
    {
        JsonArray words => words.Count == 0 || words.Any(w => Says(w) is not { } word || word == Solid),
        _ => Says(isA) is not { Length: > 0 } all || !all.Any(char.IsLetter) || all.Split(',', StringSplitOptions.TrimEntries).Contains(Solid),
    };

    private const string Solid = "Solid";
    private static string? Says(JsonNode? word) => word is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    /// <summary>A rod that leans is cut into pieces of so many metres: the box round all of it would be as wide as it is long.</summary>
    private const float Piece = 2;

    /// <summary>Each of its shapes for itself: a tree is a trunk with air beside it, and a crown high over the ground. The box round all of that (<see cref="Around"/>) refuses the whole glade.</summary>
    internal IEnumerable<HuntSolid> Apart(string name, EntityTransform stands)
    {
        var scale = MathF.Abs(stands.Scale.X);
        foreach (var one in _shapes)
        {
            var turned = stands.Rotation * one.Turned;
            Vector3 Way(Vector3 axis) => Vector3.Transform(axis, turned) * scale;
            var half = Vector3.Abs(Way(Vector3.UnitX)) * one.Half.X + Vector3.Abs(Way(Vector3.UnitY)) * one.Half.Y + Vector3.Abs(Way(Vector3.UnitZ)) * one.Half.Z;
            var reach = new Vector3(one.Radius * scale) + half;
            var (from, along) = (Vector3.Transform(one.Off, stands.Rotation) * scale, Way(Vector3.UnitY) * one.Long);
            var parts = Math.Clamp((int)MathF.Ceiling(new Vector2(along.X, along.Z).Length() / Piece), 1, 16);
            for (var i = 0; i < parts; i++)
            {
                var (a, b) = (from + along * i / parts, from + along * (i + 1) / parts);
                yield return new(name, HuntTrap.At(stands.Position, Vector3.Min(a, b) - reach), HuntTrap.At(stands.Position, Vector3.Max(a, b) + reach));
            }
        }
    }

    internal HuntSolid Around(string name, in EntityTransform stands)
    {
        var (min, max, scale) = (new Vector3(float.MaxValue), new Vector3(float.MinValue), stands.Scale.X);
        foreach (var one in _shapes)
        {
            var turned = stands.Rotation * one.Turned;
            Vector3 Way(Vector3 axis) => Vector3.Transform(axis, turned) * scale;
            var from = Vector3.Transform(one.Off, stands.Rotation) * scale;
            var to = from + Way(Vector3.UnitY) * one.Long;
            var reach = new Vector3(one.Radius * MathF.Abs(scale)) + Vector3.Abs(Way(Vector3.UnitX)) * one.Half.X + Vector3.Abs(Way(Vector3.UnitY)) * one.Half.Y + Vector3.Abs(Way(Vector3.UnitZ)) * one.Half.Z;
            (min, max) = (Vector3.Min(min, Vector3.Min(from, to) - reach), Vector3.Max(max, Vector3.Max(from, to) + reach));
        }
        return new(name, HuntTrap.At(stands.Position, min), HuntTrap.At(stands.Position, max));
    }
}

/// <summary>Everything in the game that stands still and can be bumped into. Kiln has one call for that, but it goes over all that is loaded at once, 0.2 to 0.5 s long. This one stops after two thousandths of
/// a second and goes on in the next step.</summary>
internal sealed class LiveSolids(Func<EntityId, bool> ours, Action<string> fails)
{
    private readonly Func<EntityId, bool> _ours = ours;
    private readonly Action<string> _fails = fails;
    private const double Bite = 2;
    /// <summary>The place of a thing is where its foot is: whatever leans over from farther away than that doesn't count.</summary>
    private const double Leans = 12;
    /// <summary>The game also gives shapes to what one walks through: places where something begins, or appears.</summary>
    private static readonly string[] s_air = ["Trigger", "Volume", "Spawn"];

    /// <summary>Templates don't change while a world runs.</summary>
    private readonly Dictionary<Guid, SolidShapes> _known = [];

    /// <summary>What the last look came to: things looked at, those near enough, bites, and the longest of them in milliseconds.</summary>
    internal (int All, int Near, int Bites, double Longest) Last { get; private set; }

    /// <param name="apart">Every shape for itself (<see cref="SolidShapes.Apart"/>), and not one box round each thing.</param>
    internal IHuntLook Begin(WorldPosition min, WorldPosition max, bool apart = false) => new Look(this, min, max, apart);

    private SolidShapes ShapesOf(Guid template)
    {
        if (_known.TryGetValue(template, out var known)) return known;
        JsonNode? data = null;
        try { data = Content.Templates.Get(template)?.GetJson("ColliderResourceComponent"); }
        // It has none.
        catch (Exception e) when (e is KeyNotFoundException or ArgumentException) { }
        return _known[template] = SolidShapes.Of(data);
    }

    private sealed class Look(LiveSolids all, WorldPosition min, WorldPosition max, bool apart) : IHuntLook
    {
        private readonly List<HuntSolid> _found = [];
        private IReadOnlyList<EntityId>? _things;
        private int _at, _near, _bites;
        private double _longest;

        public IReadOnlyList<HuntSolid>? Next()
        {
            var began = Stopwatch.GetTimestamp();
            double Took() => Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            var done = false;
            try
            {
                if (_things is null) _things = World.Query("StaticCollider").Entities;
                else
                    while (!(done = _at == _things.Count))
                    {
                        Takes(_things[_at++]);
                        if (Took() > Bite) break;
                    }
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
            {
                all._fails($"The hunt: nobody can tell where trees stand: {e.Message}");
                done = true;
            }
            (_bites, _longest) = (_bites + 1, Math.Max(_longest, Took()));
            if (!done) return null;
            all.Last = (_things?.Count ?? 0, _near, _bites, _longest);
            return _found;
        }

        private void Takes(EntityId thing)
        {
            if (!World.TryGetPosition(thing, out var at) || at.X < min.X - Leans || at.X > max.X + Leans || at.Z < min.Z - Leans || at.Z > max.Z + Leans || at.Y > max.Y || all._ours(thing)) return;
            _near++;
            if (Spawn.Inspect(thing) is not { Template: { } template } what || World.Transform(thing) is not { } stands) return;
            var name = what.TemplateName ?? what.DisplayName;
            if (Array.Exists(s_air, air => name.Contains(air, StringComparison.Ordinal)) || all.ShapesOf(template) is not { Any: true } shapes) return;
            if (!apart) Adds(shapes.Around(name, stands));
            else foreach (var part in shapes.Apart(name, stands)) Adds(part);

            void Adds(in HuntSolid solid)
            {
                if (solid.Max.X >= min.X && solid.Min.X <= max.X && solid.Max.Z >= min.Z && solid.Min.Z <= max.Z && solid.Max.Y >= min.Y && solid.Min.Y <= max.Y) _found.Add(solid with { One = thing });
            }
        }
    }
}
