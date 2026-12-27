// SPDX-License-Identifier: MIT
// The size of a screen of ours. Kiln gives a screen the size of its options every time it opens, and takes a Resize once: what a screen
// had when it closed says nothing about what it has now.
namespace WarHorse;

internal sealed class ScreenSize((float Width, float Height) opens, Action<float, float> resize)
{
    private (float Width, float Height) _has = opens;
    private (float Width, float Height)? _wanted;

    /// <summary>The size in the screen's options.</summary>
    internal (float Width, float Height) Opens { get; } = opens;

    /// <summary>The screen has just been opened, so it has its options' size again. Where what it showed last is still there to be drawn,
    /// it asks for that size at once, and the first frame is already right.</summary>
    internal void Opened()
    {
        _has = Opens;
        if (_wanted is { } size) Wants(size);
    }

    /// <summary>What is in the screen wants this size.</summary>
    internal void Wants((float Width, float Height) size)
    {
        _wanted = size;
        if (Math.Abs(size.Width - _has.Width) < 1 && Math.Abs(size.Height - _has.Height) < 1) return;
        _has = size;
        resize(size.Width, size.Height);
    }

    /// <summary>What was in it is gone (another page, another server): the next opening shows something else first.</summary>
    internal void Forget() => _wanted = null;
}
