// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The fine white lines behind the tips of a flyer's wings (shaders/trail.hlsl): the part that is the same for all. How strong they are at which speed is the
/// animal's (<see cref="AirMarks.Streaks"/>).</summary>
internal static class AirTrail
{
    /// <summary>What <see cref="EffectsAmount.Reduced"/> leaves.</summary>
    internal const double Reduced = 0.5;
    /// <summary>Weaker than this the shader lays none.</summary>
    internal const double Seen = 0.02;
}

/// <summary>
/// What the shader has to know at every picture, in the only numbers a running effect takes: where the camera is, the way it looks, and how strong
/// what is laid now is. shaders/trail.hlsl and shaders/rush.hlsl say the same from their side.
/// </summary>
/// <param name="X">Where the camera is: x, y, z.</param>
/// <param name="Look">The way it looks, and how strong it is.</param>
internal readonly record struct TrailWord(float X, float Y, float Z, Color Look)
{
    /// <summary>For a shader that wants to know more of the flight (shaders/gale.hlsl); null: it gets nothing of that.</summary>
    internal AirNumbers? More { get; init; }

    /// <summary>The camera's place goes as metres / 2048 + 4: Kiln lets through 0 to 16.</summary>
    private const double Scale = 2048, Shift = 4;

    internal static TrailWord Of(WorldPosition eye, Vector3 ahead, double strength) => new((float)(eye.X / Scale + Shift), (float)(eye.Y / Scale + Shift), (float)(eye.Z / Scale + Shift),
        new(Way(ahead.X), Way(ahead.Y), Way(ahead.Z), (byte)Math.Round(255 * Math.Clamp(strength, 0, 1))));

    // Kiln takes a colour for sRGB and gives the shader linear light.
    private static byte Way(float part)
    {
        var light = Math.Clamp((part + 1.0) / 2, 0, 1);
        return (byte)Math.Round(255 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1 / 2.4) - 0.055));
    }
}

/// <summary>What an effect in the air may know of the flight besides, in the eight numbers any effect of ours takes ("number0" to "number7").</summary>
/// <param name="Speed">Metres a second.</param>
/// <param name="Hard">How hard it is, for what comes once: 0 to 1.</param>
/// <param name="Left">The tips of the wings, in metres from where the animal stands and in its own axes: to its right, up, ahead.</param>
internal readonly record struct AirNumbers(float Speed, float Hard, Vector3 Left, Vector3 Right)
{
    internal const int Count = 8;
    private static readonly string[] s_names = [.. Enumerable.Range(0, Count).Select(static i => $"number{i}")];

    internal static string Name(int i) => s_names[i];
    internal float this[int i] => i switch { 0 => Speed, 1 => Hard, 2 => Left.X, 3 => Left.Y, 4 => Left.Z, 5 => Right.X, 6 => Right.Y, _ => Right.Z };
}

/// <summary>Where the camera will be in the picture that is being made: the newest one that was drawn, moved on by its last step. At 45 m/s a picture is 0.7 m.</summary>
internal sealed class DrawnEye
{
    /// <summary>Metres from one picture to the next that are a cut and no movement.</summary>
    private const double Cut = 6;
    private readonly Lock _lock = new();
    private ulong _frame;
    private WorldPosition _at;
    private (double X, double Y, double Z) _step;
    private bool _any;

    internal WorldPosition Next(ulong frame, WorldPosition at)
    {
        lock (_lock)
        {
            if (!_any || frame != _frame)
            {
                var pictures = _any && frame > _frame ? frame - _frame : 0;
                var (x, y, z) = (at.X - _at.X, at.Y - _at.Y, at.Z - _at.Z);
                _step = pictures is > 0 and < 8 && Math.Sqrt(x * x + y * y + z * z) < Cut * pictures ? (x / pictures, y / pictures, z / pictures) : default;
                (_frame, _at, _any) = (frame, at, true);
            }
            return new(_at.X + _step.X, _at.Y + _step.Y, _at.Z + _step.Z);
        }
    }
}

/// <summary>What <see cref="AirTrails"/> needs of the game's effects. Tests put their own in its place.</summary>
internal interface ITrailPlayer
{
    /// <summary>Begins an effect at one place of the body; none, if it can't be played now.</summary>
    VfxHandle Begin(string look, EntityId animal, Slot at, TrailWord word);
    bool Plays(VfxHandle line);
    void Tell(VfxHandle line, TrailWord word);
    void End(VfxHandle line);
}

/// <summary>An effect of one flyer on this screen that runs while the flight is worth it, at one or two places of its body: begun when it is strong
/// enough to be seen, ended when it hasn't been for a while.</summary>
internal sealed class AirTrails(ITrailPlayer player, EntityId animal, string look, params Slot[] places)
{
    /// <summary>Seconds without strength until they end. What was laid last has faded long before.</summary>
    internal const double Lingers = 1.5;
    private const double Again = 2;

    private readonly Slot[] _places = places;
    private readonly uint[] _running = new uint[places.Length];
    private double _strongAt = double.NegativeInfinity, _tryAt, _lookAt;

    internal bool Runs
    {
        get
        {
            for (var i = 0; i < _running.Length; i++)
                if (Volatile.Read(ref _running[i]) != 0) return true;
            return false;
        }
    }

    /// <summary>The game's main thread, every step.</summary>
    internal void Step(double now, TrailWord? word)
    {
        if (word is { } said && said.Look.A > 255 * AirTrail.Seen) _strongAt = now;
        if (!Runs)
        {
            if (now != _strongAt || now < _tryAt) return;
            (_tryAt, _lookAt) = (now + Again, now + Again);
            for (var i = 0; i < _running.Length; i++) Volatile.Write(ref _running[i], player.Begin(look, animal, _places[i], word!.Value).Value);
        }
        else if (now - _strongAt > Lingers) End();
        else if (word is { Look.A: 0 } nothing) Tell(nothing);                           // it may not be drawn any more, and then nobody else says so
        else if (now >= _lookAt)
        {
            _lookAt = now + Again;
            if (_running.Any(one => !player.Plays(new(one)))) End();       // the world ended under them, or the game took them away
        }
    }

    /// <summary>Any thread, at every picture.</summary>
    internal void Tell(TrailWord word)
    {
        for (var i = 0; i < _running.Length; i++)
            if (Volatile.Read(ref _running[i]) is not 0 and var one) player.Tell(new(one), word);
    }

    internal void End()
    {
        for (var i = 0; i < _running.Length; i++)
            if (Interlocked.Exchange(ref _running[i], 0) is not 0 and var one) player.End(new(one));
    }
}

/// <summary>Plays them through Kiln.Vfx, on this screen alone.</summary>
internal sealed class LiveTrails(Logger log) : ITrailPlayer
{
    private bool _said;

    public VfxHandle Begin(string look, EntityId animal, Slot at, TrailWord word)
    {
        try
        {
            if (!Vfx.Available) return VfxHandle.None;
            var first = new VfxParams().Set("size", word.X).Set("speed", word.Y).Set("brightness", word.Z).Set("color", word.Look);
            if (word.More is { } more)
                for (var i = 0; i < AirNumbers.Count; i++) first.Set(AirNumbers.Name(i), more[i]);
            return Vfx.PlayOn(HorseLooks.Id(look), animal, at, parameters: first, lifetime: Vfx.UntilStopped);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_said) log.Info($"The air around a flyer ({look}) is not drawn: {e.Message}");
            _said = true;
            return VfxHandle.None;
        }
    }

    public bool Plays(VfxHandle line) => Vfx.IsPlaying(line);

    public void Tell(VfxHandle line, TrailWord word)
    {
        Vfx.Set(line, "size", word.X);
        Vfx.Set(line, "speed", word.Y);
        Vfx.Set(line, "brightness", word.Z);
        Vfx.Set(line, "color", word.Look);
        if (word.More is not { } more) return;
        for (var i = 0; i < AirNumbers.Count; i++) Vfx.Set(line, AirNumbers.Name(i), more[i]);
    }

    public void End(VfxHandle line) => Vfx.Stop(line);
}
