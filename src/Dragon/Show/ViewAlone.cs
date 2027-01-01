// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The screen of what only asks how a dragon's fire and weight move this player's view (<see cref="DragonShows"/>). It sees her as the picture draws her and hands the shakes to the camera. It shows and plays nothing: that is done in the
/// round of this screen, by others that hear the same words. The game's main thread.
/// </summary>
internal sealed class ViewAlone(LiveBreaths eyes) : IFeltScreen, IBreathScreen
{
    /// <summary>Whoever begins something asks later whether it is there: a fire that isn't would begin anew at each step, and run nowhere.</summary>
    private static readonly VfxHandle s_there = new(1);

    public WorldPosition? Here() => eyes.Here();
    public WorldPosition? Eye() => eyes.Eye();
    public FlightFeel Wanted => eyes.Wanted;
    public bool Flashes => eyes.Flashes;
    public StormFelt? Pushed => eyes.Pushed;
    public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way) => eyes.Jaws(body, out mouth, out way);
    public WorldPosition? Throat(EntityId body) => eyes.Throat(body);
    public void Shake(double now, double metres, double hertz, double down) => eyes.Shake(now, metres, hertz, down);
    public void Knock(double now, Vector3 way, double metres, bool thrown) => eyes.Knock(now, way, metres, thrown);

    public void Once(string look, WorldPosition at, Quaternion turn, float size) { }
    public void Burns(WorldPosition at, double seconds, float metres) { }
    public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => s_there;
    public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines) => s_there;
    public VfxHandle Wear(string look, EntityId body, Slot slot) => s_there;
    public void CallsOff(VfxHandle look) { }
    public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) { }
    public void Stops(VfxHandle look) { }

    public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told) => s_there;
    public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told) { }
    public void Lies(string look, WorldPosition at, float seconds, IReadOnlyList<float> ground) { }
    public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes) => s_there;
    public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes) { }
    public void End(VfxHandle look, bool atOnce) { }
}
