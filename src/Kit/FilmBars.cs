// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using Kiln;

namespace WarHorse;

/// <summary>
/// The black bars of a film shot in the player's own game, and the game's own display and our panels away as long as they are there. The ride on a wild dragon has its own (<see cref="DragonRidePanel"/>): the server says when.
/// These are for a shot that each player's game has by itself (<see cref="DiveShow"/>). They come and go with a cut.
/// </summary>
internal static class FilmBars
{
    /// <summary>However long a shot is, after this many milliseconds nothing is hidden any more.</summary>
    private const long Longest = 6000;
    /// <summary>From the top, of 1080: in the lower bar; and where there is no film, over the game's own bar with what the player holds.</summary>
    internal const float SkipFrom = 1080 * (1 - DragonRidePainter.BarHigh / 2) - KeyCap.LineHeight / 2, SkipOver = DownSigns.Bottom - KeyCap.LineHeight;
    private static readonly Dictionary<GameHudPart, IDisposable> s_hidden = [];
    private static readonly WildPen s_pen = new();
    private static long s_until;

    /// <summary>What runs can be skipped: a line says how.</summary>
    internal static bool Skips { get => s_skips; set => s_skips = value; }
    private static volatile bool s_skips;
    private static Func<RideAction, string?> s_named = static _ => null;

    internal static bool There => Environment.TickCount64 < Interlocked.Read(ref s_until);

    /// <summary>The game's main thread.</summary>
    internal static void Shows(bool there)
    {
        Interlocked.Exchange(ref s_until, there ? Environment.TickCount64 + Longest : 0);
        if (!there)
        {
            foreach (var held in s_hidden.Values) held.Dispose();
            s_hidden.Clear();
            return;
        }
        foreach (var part in DragonRidePanel.Away.Concat(DragonRidePanel.AwayInFilm))
        {
            if (s_hidden.ContainsKey(part)) continue;
            try { if (Ui.GameHud.PartsAvailable) s_hidden[part] = Ui.GameHud.Hide(part); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it stays, and is only in the way
        }
    }

    /// <summary>At every step of the player's game: also where nobody has said that it is over.</summary>
    internal static void Step()
    {
        if (s_hidden.Count > 0 && !There) Shows(false);
    }

    /// <param name="named">What stands on the key of an action; null: nobody knows.</param>
    internal static void Attach(Func<RideAction, string?> named)
    {
        s_named = named;
        Ui.Frame += Draw;
    }

    internal static void Detach()
    {
        Ui.Frame -= Draw;
        Shows(false);
        Skips = false;
    }

    private static void Draw(UiDraw ui)
    {
        if (!There && !Skips || Ui.Screens.Current.CoversWorld) return;
        var unit = ui.Height / 1080f;
        var pen = s_pen.On(ui, 0, 0, unit);
        if (There) DragonRidePainter.Bars(pen, 1, ui.Width / unit);
        if (!Skips) return;
        pen.Alpha = 1;
        KeyCap.Line(pen, s_named(RideAction.Interact), Texts.Local("key/interact"), Texts.Local("film/skip"), ui.Width / unit / 2, There ? SkipFrom : SkipOver);
    }
}
