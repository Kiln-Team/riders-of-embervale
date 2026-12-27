// SPDX-License-Identifier: MIT
// The trap in the hand of the player whose game this is: what they look at, the two keys, the ghost in the world and the line below it. What is decided stands in TrapHand.
#pragma warning disable KILNX033  // world faces, the frame event
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed class TrapHandPanel(Action<TrapAsk> asks, Logger log)
{
    /// <summary>The game's steps stop while a menu is open: after so many milliseconds without one nothing is shown.</summary>
    private const long Quiet = 300;
    /// <summary>A batch of faces is given in small numbers from one place. So far from that place another is begun.</summary>
    private const double OriginFor = 400;

    private readonly TrapHand _hand = new(asks);
    private IDisposable? _frames;
    private WorldFaceBatch? _ghost;
    private WorldPosition _origin;
    private TrapHand.View? _drawn;
    private IReadOnlyList<WorldFace> _faces = [];
    /// <summary>Read on the render thread.</summary>
    private volatile Seen? _seen;
    private bool _hidden = true, _said;

    private sealed record Seen(TrapHand.View View, WorldPosition Feet, Vector3 Looks, long At);

    internal void Attach() => _frames = Events.On<RenderFrameEvent>(Draw);

    internal void Detach()
    {
        _frames?.Dispose();
        _frames = null;
        _seen = null;
        _ghost?.Dispose();
        _ghost = null;
    }

    internal void Receive(TrapSays says) => _hand.Receive(says, Environment.TickCount64);

    /// <summary>Another server, or none.</summary>
    internal void Forget()
    {
        _hand.Forget();
        _seen = null;
    }

    /// <summary>One step of the player's game, on its main thread. While they hold a trap, the attack and the block key are the trap's: the game would have them drink it.</summary>
    internal void Step(ref GameInputSample sample)
    {
        if (TrapItem.Id is not { IsNone: false } trap || sample.HeldItem != trap)
        {
            if (_seen is null) return;
            Forget();
            return;
        }
        // Without a camera there is no ghost: the keys stay the game's, and the item's own use lays the trap ahead of the player (LiveTraps.Cast).
        if (Stands() is not { } here) return;
        var (sets, turns) = (sample.IsHeld(GameAction.PrimaryAttack), sample.IsHeld(GameAction.Block) || sample.IsHeld(GameAction.SecondaryAttack));
        sample.Release(GameAction.PrimaryAttack);
        sample.Release(GameAction.SecondaryAttack);
        sample.Release(GameAction.Block);
        _hand.Step(_hand.Aim(here.Feet, here.Looks, Crosshair.TryGet(out var hit) && hit is { IsHit: true } ? hit.Position : null), sets, turns, Environment.TickCount64);
        _seen = _hand.Shown is { } view ? new(view, here.Feet, here.Looks, Environment.TickCount64) : null;
    }

    /// <remarks>By the camera, which any thread may read. The world's own positions answer only on the server's tick thread, and this runs on the main thread.</remarks>
    private (WorldPosition Feet, Vector3 Looks)? Stands()
    {
        try
        {
            return TrapHand.Stands(Render.Camera);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            if (!_said) log.Warn($"The trap's ghost can't be shown: {e.Message}. The trap can still be set up with the attack key.");
            _said = true;
            return null;
        }
    }

    // ------------------------------------------------------------------------------------------------------ the render thread

    private void Draw(RenderFrameEvent e)
    {
        var seen = _seen;
        if (seen is null || Environment.TickCount64 - seen.At > Quiet || !e.PlayHudShown)
        {
            Hide();
            return;
        }
        var color = seen.View.Says?.No switch { null or TrapNo.NotReady => TrapGhost.Waits, TrapNo.None => TrapGhost.Good, _ => TrapGhost.Bad };
        Ghost(e, seen, color);

        var (x, y, scale) = (e.Width / 2, e.Height * 0.70f, e.Scale);
        var words = TrapWords.Of(seen.View.Says, seen.Feet, seen.Looks, static (key, args) => Texts.Local(key, args));
        e.PlayHud.Text(x, y, words, color.WithAlpha(255), 24 * scale, TextAlign.Center, TextStyle.Outline);
        e.PlayHud.Text(x, y + 34 * scale, Texts.Local("trap/keys"), Color.White.WithAlpha(215), 18 * scale, TextAlign.Center, TextStyle.Outline);
        foreach (var mark in seen.View.Says?.Marks ?? [])
            e.World.Label(mark.Middle with { Y = Math.Min(mark.Middle.Y + mark.Half.Y, seen.Feet.Y + 6) }, Texts.Local(TrapWords.Names[mark.Is]), TrapGhost.Mark.WithAlpha(255), 18 * scale);
    }

    private void Ghost(RenderFrameEvent e, Seen seen, Color color)
    {
        if (_drawn != seen.View || _ghost is null)
        {
            _drawn = seen.View;
            var pose = seen.View.Pose;
            // Until it is judged it stands at the height of what they look at; then on the ground the server found.
            if (seen.View.Says is { No: TrapNo.None } says) pose = pose with { Bait = pose.Bait with { Y = says.Ground } };
            var begins = _ghost is null || _origin.DistanceTo(pose.Bait) > OriginFor || _ghost.State == WorldFaceBatchState.Ended;
            if (begins) _origin = pose.Bait;
            _faces = TrapGhost.Draw(pose, _origin, seen.View.Says, color);
            if (begins)
            {
                _ghost?.Dispose();
                _ghost = Render.CreateFaces([.. _faces], Options(false), "The ghost of a dragon trap");
                _hidden = false;
            }
            else _ghost!.SetFaces([.. _faces]);
        }
        if (_ghost!.State == WorldFaceBatchState.Live)
        {
            if (_hidden) _ghost.SetOptions(Options(_hidden = false));
            return;
        }
        // No faces in this game: the same as lines over the picture.
        foreach (var face in _faces)
            if (e.World.ToScreen(HuntTrap.At(_origin, face.Corner + face.EdgeV / 2), out var a) && e.World.ToScreen(HuntTrap.At(_origin, face.Corner + face.EdgeV / 2 + face.EdgeU), out var b)) e.PlayHud.Line(a, b, face.Color, 2);
    }

    /// <summary>Behind a hill or a tree it is seen faintly.</summary>
    private WorldFaceOptions Options(bool hidden) => new() { Origin = _origin, Depth = WorldFaceDepth.TestedOrPlain, OccludedAlpha = 0.3f, Hidden = hidden };

    private void Hide()
    {
        if (_hidden || _ghost is null) return;
        _hidden = true;
        _ghost.SetOptions(Options(true));
    }
}
