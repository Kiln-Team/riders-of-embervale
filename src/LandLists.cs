// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What the game has written down about its land: the map of its regions, and what each of its grounds is made of. Kiln reads both at the first question about them, and that used to come in the step in which the
/// first player arrived. Both may be asked for on any thread, so it is done beside the step (<see cref="Beside"/>) as soon as a world goes, before anybody is in it.
/// </summary>
internal sealed class LandLists
{
    /// <summary>It is still being asked for: nobody may take that for an answer.</summary>
    private static readonly Task<VoxelMaterialCatalog> s_later = new TaskCompletionSource<VoxelMaterialCatalog>().Task;

    private readonly Beside _beside;
    private readonly Errand _ahead;
    private Task<VoxelMaterialCatalog>? _grounds;
    private bool _began, _again;

    internal LandLists(Beside beside, Func<Logger?> log)
    {
        _beside = beside;
        _ahead = new(beside, new("The game's lists of its land", log) { Side = Side.Beside }, Goes);
    }

    /// <summary>Once: what is read stays.</summary>
    internal void Begins()
    {
        if (_began) return;
        _began = true;
        _ahead.Go();
    }

    private void Goes()
    {
        try
        {
            // The names of the regions are only looked up with the first answer.
            if (Biomes.Extent is { } map) _ = Biomes.At(new(map.MinX + map.Columns * map.CellSize / 2, 0, map.MinZ + map.Rows * map.CellSize / 2));
        }
        catch (KilnUnavailableException) { }   // that one place has no name; whoever asks for another hears about that one
        _grounds = Content.LoadVoxelMaterialsAsync("en");
    }

    /// <summary>The game's list of its grounds and what one digs out of each. Not complete as long as it is read; null where Kiln can't read it. Where the question ahead came too early it is asked once more.</summary>
    internal Task<VoxelMaterialCatalog>? Grounds
    {
        get
        {
            if (_ahead.Out && !_beside.Runs) _beside.Rests();
            if (_ahead.Out) return s_later;
            if (_grounds is null || !_again && _grounds is { IsCompleted: true } and not { IsCompletedSuccessfully: true, Result.Available: true })
            {
                try { _grounds = Content.LoadVoxelMaterialsAsync("en"); }
                catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
                _again = true;
            }
            return _grounds;
        }
    }
}
