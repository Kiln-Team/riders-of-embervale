// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Every time of the scene in which a beaten dragon is finished, in seconds from the moment in which her clip and that of whoever does it begin together (out/dragon/finish/SCENE.md). The cuts of the film are beside it, in
/// <see cref="FinishShow.Views"/>.</summary>
internal static class FinishTimes
{
    /// <summary>So long they may take to the place where their clip begins, with the seat that takes them there. Whoever isn't there by then finishes her at once, as without a scene.</summary>
    internal const double ThereWithin = 4;
    /// <summary>The spear is home: from here on she dies in the picture of it, whatever becomes of anybody. Until then she would die as she does without a scene.</summary>
    internal static readonly double Blow = HuntClips.Slain is null ? 4.43 : DragonTables.Moment(HuntClips.SlainName, "struck");
    /// <summary>She lies still, and the last smoke rises.</summary>
    internal static readonly double Still = HuntClips.Slain is null ? 7.6 : DragonTables.Moment(HuntClips.SlainName, "still");
    /// <summary>They stand beside her on their own feet again, and have their own view back. What she leaves lies there from now on.</summary>
    internal static readonly double Ends = HuntClips.Slain?.Seconds ?? 8.6;
    /// <summary>From the prompt until so long after the end nothing hurts them.</summary>
    internal const double SafeAfter = 1;
    /// <summary>Interact has to stay down so long to skip it.</summary>
    internal const double SkipHeld = 0.6;
    /// <summary>It came to nothing, and she lives: she lies there for so long yet, at least.</summary>
    internal const double LiesAgain = 10;
}

/// <summary>How whoever finishes her is.</summary>
internal enum FinisherIs : byte
{
    /// <summary>On the way to the place where their clip begins; and there, or in it.</summary>
    Comes, Stands,
    /// <summary>They are here and well, but nothing carries them there, or not any more.</summary>
    Cant,
    /// <summary>They have left the game, are dead, or somewhere else altogether.</summary>
    Gone,
}

/// <summary>What has become of the scene, for the hunt.</summary>
internal enum FinishSays : byte
{
    /// <summary>It runs, and nothing is decided.</summary>
    Runs,
    /// <summary>The blow has fallen: she dies in the clip that is on.</summary>
    Struck,
    /// <summary>There is none, they skip it, or they are gone before the blow: she dies as she does without one, and what she leaves is there for all who hurt her.</summary>
    AtOnce,
    /// <summary>She was taken away before the blow, or everything stopped.</summary>
    Lost,
}

/// <summary>How it ended, for the log.</summary>
internal enum FinishEnd : byte
{
    /// <summary>At its end; and they held interact.</summary>
    Whole, Skipped,
    /// <summary>They left, died or were taken somewhere else; and nothing carries them there, or not any more.</summary>
    Gone, Cant,
    /// <summary>They weren't there in time; and the hunt was ended, or everything stopped.</summary>
    TooLong, CalledOff,
}

/// <summary>What the scene needs of the running game.</summary>
internal interface IFinishStage
{
    FinisherIs Finisher { get; }
    /// <summary>Both clips begin in this step.</summary>
    void Begins();
    /// <summary>In every step.</summary>
    /// <param name="at">Seconds since the clips began; null: they are still on their way.</param>
    void Goes(double? at, double seconds);
    /// <summary>The blow falls now.</summary>
    void Strikes();
    /// <summary>It is over, once: they are on their feet beside her with their own view, and after <see cref="FinishTimes.SafeAfter"/> everything is as ever.</summary>
    void Ends(FinishEnd how);
}

/// <summary>
/// The scene in which one player finishes a beaten dragon. The server has its clock, and that goes by the wall as the clips on every screen do: however long the server's steps are, the blow falls in the first of them after its
/// second. The hunt reads <see cref="Says"/>, and hands her over to her death with the blow; from then on this goes on by itself until they are let go, whatever becomes of the hunt.
/// </summary>
internal sealed class FinishScene(EntityId who, IFinishStage stage, Action<string>? say = null)
{
    private double _comes;
    private bool _skips;

    internal EntityId Who => who;
    /// <summary>Seconds since both clips began; null: not yet.</summary>
    internal double? At { get; private set; }
    internal FinishSays Says { get; private set; }
    /// <summary>Nothing of it is left but the second in which nothing hurts them.</summary>
    internal bool Over { get; private set; }

    /// <param name="passes">All of the time since the last step.</param>
    internal void Tick(double passes)
    {
        if (Over) return;
        try { Step(passes); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // They already took the prompt. A failed seat or clip costs nobody the kill and doesn't stop all future hunts.
            Ends(FinishSays.AtOnce, FinishEnd.Cant);
            say?.Invoke($"the finishing scene stopped early: {e.Message}");
        }
    }

    private void Step(double passes)
    {
        if (At is { } at) At = at + passes;
        else _comes += passes;
        var they = stage.Finisher;
        // They have taken it, so she dies of it, whether they are there to see it or not: the line may have broken.
        if (they is FinisherIs.Gone or FinisherIs.Cant) Ends(FinishSays.AtOnce, they == FinisherIs.Gone ? FinishEnd.Gone : FinishEnd.Cant);
        else if (At is null && _comes > FinishTimes.ThereWithin || _skips) Ends(FinishSays.AtOnce, _skips ? FinishEnd.Skipped : FinishEnd.TooLong);
        else if (At is null && they == FinisherIs.Stands)
        {
            At = 0;
            stage.Begins();
        }
        if (At >= FinishTimes.Blow && Says == FinishSays.Runs)
        {
            Says = FinishSays.Struck;
            stage.Strikes();
        }
        if (Over) return;
        if (At >= FinishTimes.Ends) Ends(FinishSays.Struck, FinishEnd.Whole);
        else stage.Goes(At, passes);
    }

    /// <summary>They have held interact for long enough. Before the blow she dies at once then; after it she dies on without them.</summary>
    internal void Skip() => _skips = true;

    /// <summary>She is gone, or everything stops: they are let go now.</summary>
    internal void Breaks()
    {
        if (!Over) Ends(FinishSays.Lost, FinishEnd.CalledOff);
    }

    /// <param name="says">What becomes of her, if that isn't decided yet.</param>
    private void Ends(FinishSays says, FinishEnd how)
    {
        Over = true;
        if (Says == FinishSays.Runs) Says = says;
        try { stage.Ends(At >= FinishTimes.Ends ? FinishEnd.Whole : how); }
        catch (Exception e) when (e is not OutOfMemoryException) { say?.Invoke($"the finishing scene couldn't close cleanly: {e.Message}"); }
    }
}
