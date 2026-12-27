// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Every number of the round that is right for all animals that run with their rider (<see cref="RunLife"/> has what is an animal's own). Metres and seconds.</summary>
internal static class RunNumbers
{
    /// <summary>The way is looked at in pieces so long, shorter where it turns by so many degrees sooner; and anew once it has gone so far, or so many seconds have passed.</summary>
    internal const double Sample = 2, SampleTurns = 30, LookEvery = 1, LooksAfter = 0.2;
    /// <summary>So much room it leaves on the outside of its round, where it would brush along a wall or a bank.</summary>
    internal const double Side = 0.7;
    /// <summary>It comes to a stand so far before what is in its way.</summary>
    internal const double Margin = 1.5;
    /// <summary>And it looks so many seconds of its pace farther than it needs to brake, and never less far than this.</summary>
    internal const double LooksOn = 0.5, LooksLeast = 6;
    /// <summary>Degrees a second by which its turning builds up or fades in a second.</summary>
    internal const double TurnBuilds = 240;
    /// <summary>One that comes on by less than <see cref="WildNumbers.StuckBelow"/> of its pace stands at something; so often it may, and then there is no way.</summary>
    internal const int Holds = 3;
    /// <summary>Seconds from the beginning of a leap until it is off the ground.</summary>
    internal const double LeapsOff = 0.2;
    /// <summary>What it may step over beside its way, up or down.</summary>
    internal const double Bumps = 0.75;
    /// <summary>Its chest is so high over the ground: the rays for walls go from there.</summary>
    internal const double Chest = 1.1;
    /// <summary>Seconds after which one that isn't steered as told gives up its round.</summary>
    internal const double Refused = 1;
    /// <summary>From this share of its pace on its gallop is as fast as the one its throws are made for.</summary>
    internal const double AtItsPace = 0.98;
    /// <summary>Its rider's keys have to lean so far to the side that it shows.</summary>
    internal const double LeansShow = 0.35;
    /// <summary>Who falls or lets go gets off once it is slower than this, metres a second.</summary>
    internal const double GetsOffBelow = 3;
    /// <summary>A leap ends so far before the end of what has to be free and level.</summary>
    internal const double LandsWithRoom = 2;
    /// <summary>The ground where it lands is as high as where it takes off, within so much.</summary>
    internal const double LeapLevel = 1;
    /// <summary>It may leap while its way bends no sharper than the round does, by this factor.</summary>
    internal const double LeapsStraight = 1.2;
}
