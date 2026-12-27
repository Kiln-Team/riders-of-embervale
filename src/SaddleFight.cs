// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>Where a rider looks as they strike.</summary>
internal enum BlowSide : byte { Ahead, Left, Right }

/// <summary>What a rider makes of an attack of the game.</summary>
/// <param name="Layer">Our swing, by the name of its clip; null: they only stay seated.</param>
/// <param name="Lasts">Seconds until it is over.</param>
/// <param name="Held">It is no swing, but held for as long as the key is.</param>
internal readonly record struct SaddleBlow(string? Layer, double Lasts = 0, bool Held = false);

/// <summary>The same by the numbers the graph goes by, for each side.</summary>
/// <param name="Mark">One of the layers with the arms at rest. It is sent right before the swing and says which attack of the game that is for: two in a row can be the same swing.</param>
/// <param name="Between">For each side what is sent for one step while that same swing still goes on (<see cref="SaddleFight.Between"/>).</param>
internal readonly record struct Strike(uint Ahead, uint Left, uint Right, uint Mark, double Lasts, bool Held, (uint Ahead, uint Left, uint Right) Between = default)
{
    /// <summary>What to send now, and with which mark before it.</summary>
    /// <param name="last">The last layer of ours they were sent. It is what every screen has and what the game takes back with the body, so all of them come to the same swing. After an attack that is over
    /// it is the arms at rest; a swing that is over a little before its attack counts as going on, and gets its step between without need.</param>
    /// <remarks>What comes between has no mark, so the attack hasn't begun with it (<see cref="AimPlaces.Begun"/>), and its swing is sent in the next step. Without marks nobody could tell, and nothing comes between.</remarks>
    internal (uint Mark, uint Layer) Layer(BlowSide side, uint last)
    {
        var (wanted, between) = side switch { BlowSide.Left => (Left, Between.Left), BlowSide.Right => (Right, Between.Right), _ => (Ahead, Between.Ahead) };
        return wanted == last && between != 0 && Mark != 0 ? (0, between) : (Mark, wanted);
    }
    internal bool Is(uint layer) => layer != 0 && (layer == Ahead || layer == Left || layer == Right);
}

/// <summary>
/// A rider strikes and wards off (art/anim/fighting.py). Every such move of the game takes the whole body from the feet up: in the saddle somebody stood up on the horse for it, and laid over the seat
/// its cuts wring the chest until it faces backwards, a hammer goes through the horse, and a dagger comes no lower than a man's head. So these are swings of our own, from the waist up,
/// with the blow at the moment in which the game counts the hit. The game hits with the weapon where it is in the hand, so they hit where they go: down beside the horse, on the side the rider looks to.
/// The arms of a swing take nothing on from a turn of the back beneath it, so each side has its own.
/// </summary>
internal static class SaddleFight
{
    /// <summary>The state of the game that ours are like: a wand's swing. It lies over the whole body from the waist up, plays once, and is let go of by itself.</summary>
    internal const string Like = "SM_Wand_Overlay/Attack_Magic_Wand_01";
    internal const string Root = "saddle_hit_";
    private const string Right = Root + "right", Left = Root + "left", Down = Root + "down", Back = Root + "back", Heavy = Root + "heavy", Both = "_both", Slow = "_slow", ToLeft = "_left", ToRight = "_right",
        KnifeRight = Root + "knife_right", KnifeLeft = Root + "knife_left", Knives = Root + "knives", Guard = Root + "guard", GuardSingle = Guard + "_single";
    /// <summary>Seconds in which one goes over into the next.</summary>
    internal const float Blends = 0.1f;
    /// <summary>One picture, held (<see cref="SaddleAim.HoldSpeed"/>).</summary>
    private const float Still = SaddleAim.HoldSpeed;

    /// <summary>Our swings: the clip of each and how fast it plays. A clip slower or faster is a swing of its own, for the attacks of the game that hit later or sooner.</summary>
    private static readonly IReadOnlyDictionary<string, (string Clip, float Speed)> Swings = new Dictionary<string, (string, float)>(StringComparer.Ordinal)
    {
        [Right] = (Right, 1), [Left] = (Left, 1), [Down] = (Down, 1), [Back + ToLeft] = (Back + ToLeft, 1), [Back + ToRight] = (Back + ToRight, 1), [Down + ToLeft] = (Down + ToLeft, 1), [Down + ToRight] = (Down + ToRight, 1),
        [Heavy] = (Heavy, 1), [Heavy + ToLeft] = (Heavy + ToLeft, 1), [Heavy + ToRight] = (Heavy + ToRight, 1),
        [Right + Both] = (Right + Both, 1), [Right + Both + Slow] = (Right + Both, .8f), [Left + Both] = (Left + Both, 1), [Left + Both + Slow] = (Left + Both, .85f), [Down + Both] = (Down + Both, 1),
        [Back + Both + ToLeft] = (Back + Both + ToLeft, 1), [Back + Both + ToRight] = (Back + Both + ToRight, 1), [Down + Both + ToLeft] = (Down + Both + ToLeft, 1), [Down + Both + ToRight] = (Down + Both + ToRight, 1),
        [Heavy + Both] = (Heavy + Both, 1), [Heavy + Both + ToLeft] = (Heavy + Both + ToLeft, 1), [Heavy + Both + ToRight] = (Heavy + Both + ToRight, 1),
        [KnifeRight] = (KnifeRight, 1), [KnifeLeft] = (KnifeLeft, 1), [Knives] = (Knives, 1),
        [Guard] = (Guard, Still), [GuardSingle] = (GuardSingle, Still), [Guard + Both] = (Guard + Both, Still),
    };

    /// <summary>What a swing ahead becomes for somebody who looks to a side, where the hit falls at the same time: the three blows of a chain are three there too, forward along that side, back, and from above.
    /// A dagger hits on the side of its hand, and the last blow of two on both.</summary>
    internal static readonly IReadOnlyDictionary<string, (string Left, string Right)> Sides = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
    {
        [Right] = (Left, Right), [Left] = (Back + ToLeft, Back + ToRight), [Down] = (Down + ToLeft, Down + ToRight), [Heavy] = (Heavy + ToLeft, Heavy + ToRight),
        [Right + Both] = (Left + Both, Right + Both), [Left + Both] = (Back + Both + ToLeft, Back + Both + ToRight), [Down + Both] = (Down + Both + ToLeft, Down + Both + ToRight),
        [Right + Both + Slow] = (Left + Both + Slow, Right + Both + Slow), [Heavy + Both] = (Heavy + Both + ToLeft, Heavy + Both + ToRight),
        // Those two are for the late blows of a great sword and for a whirl. To a side they are other ones than the blows they follow.
        [Back + Both + ToRight] = (Back + Both + ToLeft, Back + Both + ToRight), [Back + Both + ToLeft] = (Left + Both + Slow, Right + Both + Slow),
    };

    /// <summary>Seconds each clip takes (the last key of its move in art/anim/fighting.py).</summary>
    internal static readonly IReadOnlyDictionary<string, double> Seconds = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [Right] = 1.12, [Left] = 1.14, [Down] = 1.26, [Back + ToLeft] = 1.14, [Back + ToRight] = 1.14, [Down + ToLeft] = 1.28, [Down + ToRight] = 1.28, [Heavy] = 2.0, [Heavy + ToLeft] = 2.0, [Heavy + ToRight] = 2.0,
        [Right + Both] = 1.42, [Left + Both] = 1.5, [Down + Both] = 1.46, [Back + Both + ToLeft] = 1.5, [Back + Both + ToRight] = 1.5, [Down + Both + ToLeft] = 1.5, [Down + Both + ToRight] = 1.5,
        [Heavy + Both] = 2.14, [Heavy + Both + ToLeft] = 2.14, [Heavy + Both + ToRight] = 2.14,
        [KnifeRight] = 1.0, [KnifeLeft] = 1.0, [Knives] = 1.5, [Guard] = .5, [GuardSingle] = .5, [Guard + Both] = .5,
    };

    private const string Sword = "SM_Attack_Sword_Shield_FullBody/", Long = "SM_Attack_Hammer_FullBody/", Great = "SM_Attack_Greatsword_FullBody/", Pair = "SM_Attack_Dual_Daggers_FullBody/";

    /// <summary>What becomes of each attack of the game, by the name of its state. The second is for a weapon that takes both hands, where one state serves all weapons.</summary>
    internal static readonly IReadOnlyDictionary<string, (string? Layer, string? Long)> Attacks = new Dictionary<string, (string?, string?)>(StringComparer.Ordinal)
    {
        [Sword + "Attack_Sword_Shield_01"] = (Right, null), [Sword + "Attack_Sword_Shield_02"] = (Left, null), [Sword + "Attack_Sword_Shield_03"] = (Down, null),
        [Sword + "Attack_Heavy"] = (Heavy, null), [Sword + "Attack_Weapon_Skill"] = (Down, null), [Sword + "Attack_Jump_Uppercut"] = (Right, null),
        [Sword + "Final_Strike_Slash"] = (Heavy, null), [Sword + "Final_Strike_Stab"] = (Heavy, null),

        [Long + "Attack_Axe_01"] = (Right + Both, null), [Long + "Attack_Axe_02"] = (Left + Both, null), [Long + "Attack_Axe_03"] = (Down + Both, null),
        [Long + "Attack_Hammer_OverHead_01"] = (Right + Both + Slow, null), [Long + "Attack_Hammer_OverHead_02"] = (Heavy + Both, null),
        [Long + "Attack_Hammer_Whirl_01"] = (Right + Both, null), [Long + "Attack_Hammer_Whirl_02"] = (Back + Both + ToRight, null), [Long + "Attack_Hammer_Whirl_03"] = (Back + Both + ToRight, null),
        [Long + "Attack_Heavy_01"] = (Heavy + Both, null), [Long + "Attack_Heavy_02"] = (Down + Both, null), [Long + "Attack_Skill_Whirlwind_Hammer"] = (Right + Both, null),
        [Long + "Attack_Weapon_Skill_Start"] = (Heavy + Both, null), [Long + "Attack_Weapon_Skill_Loop"] = (null, null), [Long + "Attack_Weapon_Skill_End"] = (null, null),
        [Long + "Attack_Jump_Uppercut"] = (Right + Both, null), [Long + "Final_Strike_Hammer"] = (Heavy + Both, null),

        [Great + "Attack_Greatsword_01"] = (Right + Both, null), [Great + "Attack_Greatsword_02"] = (Left + Both, null), [Great + "Attack_Greatsword_03"] = (Down + Both, null),
        [Great + "Attack_Greatsword_04"] = (Back + Both + ToRight, null), [Great + "Attack_Greatsword_05"] = (Back + Both + ToLeft, null),
        [Great + "Attack_Greatsword_01_OLD"] = (Right + Both, null), [Great + "Attack_Greatsword_02_OLD"] = (Down + Both, null), [Great + "Attack_Greatsword_03_OLD"] = (Right + Both + Slow, null),
        [Great + "Attack_Greatsword_Heavy"] = (Heavy + Both, null), [Great + "Attack_Greatsword_Weapon_Skill"] = (Right + Both, null),
        [Great + "Attack_Jump_Uppercut"] = (Right + Both, null), [Great + "Final_Strike_Slash"] = (Heavy + Both, null),

        [Pair + "Attack_Dual_Daggers_01"] = (KnifeRight, null), [Pair + "Attack_Dual_Daggers_02"] = (KnifeLeft, null), [Pair + "Attack_Dual_Daggers_03"] = (KnifeRight, null),
        [Pair + "Attack_Dual_Daggers_04"] = (KnifeLeft, null), [Pair + "Attack_Dual_Daggers_05"] = (Knives, null), [Pair + "Attack_Heavy"] = (Knives, null),
        [Pair + "Attack_Weapon_Skill_Start"] = (Right, null), [Pair + "Attack_Weapon_Skill"] = (null, null), [Pair + "Attack_Weapon_Skill_End"] = (null, null),
        [Pair + "Attack_Jump_Uppercut"] = (Right, null), [Pair + "Final_Strike_Dual_Daggers"] = (Knives, null),
        [Pair + "Post_Parry_Attack_Dual_Daggers"] = (KnifeRight, null), [Pair + "Post_Parry_Attack_Kick_Dual_Daggers"] = (null, null),

        ["SM_Main/Dodge_Attack_FullBody"] = (Down, Down + Both), ["SM_Main/Sneak_Attack_FullBody"] = (Heavy, Heavy + Both), ["SM_Main/Attack_Skill_Kick_FullBody"] = (null, null),
        ["SM_Jump_Attack_FullBody/Jump_Attack_Start_FullBody"] = (null, null), ["SM_Jump_Attack_FullBody/Jump_Attack_Loop_FullBody"] = (null, null),
        ["SM_Jump_Attack_FullBody/Jump_Attack_End_FullBody"] = (Down, Down + Both),
        ["SM_Main/Block_FullBody"] = (GuardSingle, Guard + Both), ["SM_Main/Parry_FullBody"] = (GuardSingle, Guard + Both),
        ["SM_Melee_Attack_FullBody/Attack_Unarmed_FullBody"] = (KnifeRight, null),                                   // fists: from up there they reach nothing that stands on the ground
    };

    /// <summary>What goes on the graph, each with the name of its clip and its speed.</summary>
    internal static IEnumerable<(string Name, PlayerAnimState State)> States =>
        Swings.Select(s => (s.Key, new PlayerAnimState(RiderStates.NameOf(s.Key), SaddleAim.ClipOf(s.Value.Clip), Like) { Loop = false, Speed = s.Value.Speed, BlendIn = Blends }));

    /// <summary>What a rider with this in hand makes of an attack.</summary>
    internal static SaddleBlow Of(string attack, AimArms arms, BlowSide side = BlowSide.Ahead)
    {
        var (layer, both) = Attacks[attack];
        if (arms == AimArms.Long) layer = both ?? layer;
        if (arms == AimArms.Shield && layer == GuardSingle) layer = Guard;
        if (layer is null) return default;
        if (side != BlowSide.Ahead && Sides.TryGetValue(layer, out var to)) layer = side == BlowSide.Left ? to.Left : to.Right;
        return new(layer, Lasts(layer), Swings[layer].Speed == Still);
    }

    /// <summary>Seconds one of our swings takes, at the speed it plays.</summary>
    internal static double Lasts(string layer)
    {
        var (clip, speed) = Swings[layer];
        return speed == Still ? double.PositiveInfinity : Seconds[clip] / speed;
    }

    /// <summary>How heavy the blow of a swing is, from 0 to 1: what a rider feels of it as it lands.</summary>
    internal static double Weight(string layer) =>
        layer.StartsWith(Heavy, StringComparison.Ordinal) ? layer.Contains(Both, StringComparison.Ordinal) ? 1 : .8 : layer.Contains(Both, StringComparison.Ordinal) ? .5 : layer == Knives ? .4 : layer.StartsWith(Root + "knife", StringComparison.Ordinal) ? 0 : .25;

    /// <summary>From when to when the drawn blade passes the side it strikes at, in seconds of the swing; null for one that strikes nobody.</summary>
    internal static (double From, double To)? Passes(string layer) =>
        Swings.TryGetValue(layer, out var swing) && BlowReach.Passes.TryGetValue(swing.Clip[Root.Length..], out var of) ? (of.From / swing.Speed, of.To / swing.Speed) : null;

    /// <summary>
    /// What is sent for one step before a swing that is asked for again while it still goes on: fists have one attack for every blow, and somebody can hit, turn their head and hit again. The graph has no way
    /// from a state into itself, so nobody would see the second one; out of another swing it begins anew (measured with the game's own graph code). Nobody sees that one step. A screen that misses it shows this
    /// swing in its place, so it is one for the same hands. Null for a guard, which is held.
    /// </summary>
    internal static string? Between(string layer) => layer switch
    {
        _ when Swings[layer].Speed == Still => null,
        KnifeRight => KnifeLeft,
        KnifeLeft or Knives => KnifeRight,
        _ when layer.Contains(Both, StringComparison.Ordinal) => layer == Down + Both ? Right + Both : Down + Both,
        Down => Right,
        _ => Down,
    };

    /// <summary>The side of a look, in degrees to the right of the horse's nose. The cuts ahead go across from one side of its neck to the other, and serve for the looks between.</summary>
    internal static BlowSide SideOf(int look) => look switch { <= -60 => BlowSide.Left, >= 60 => BlowSide.Right, _ => BlowSide.Ahead };
}

/// <summary>The attacks by the numbers of the graph, for whatever a rider has in hand.</summary>
/// <param name="ids">Our states that are live, by the names of their clips.</param>
/// <param name="numbers">The numbers of an attack of the game, by the name in <see cref="SaddleFight.Attacks"/>.</param>
internal sealed class Strikes(IReadOnlyDictionary<string, uint> ids, Func<string, IEnumerable<uint>> numbers)
{
    private static readonly AimArms[] Hands = [AimArms.None, AimArms.Shield, AimArms.Blade, AimArms.Long, AimArms.Pair];
    private readonly FrozenDictionary<(uint, AimArms), Strike> _all = All(ids, numbers);
    private readonly FrozenDictionary<uint, BlowSide> _sides = AimSeat.AsideSteps.Where(a => ids.ContainsKey(AimSeat.Turn(a))).ToFrozenDictionary(a => ids[AimSeat.Turn(a)], SaddleFight.SideOf);

    internal static readonly Strikes None = new(FrozenDictionary<string, uint>.Empty, _ => []);

    private static FrozenDictionary<(uint, AimArms), Strike> All(IReadOnlyDictionary<string, uint> ids, Func<string, IEnumerable<uint>> numbers)
    {
        // The attacks of a chain stand one behind the other, so none has the mark of the one before it.
        uint[] marks = [.. new[] { SaddleAim.Lower, SaddleAim.LowerStaff, SaddleAim.LowerCast }.Where(ids.ContainsKey).Select(n => ids[n])];
        var all = new Dictionary<(uint, AimArms), Strike>();
        foreach (var (attack, i) in SaddleFight.Attacks.Keys.Select((a, i) => (a, i)))
        {
            uint[] known = [.. numbers(attack).Where(n => n != 0)];
            foreach (var arms in Hands)
            {
                uint Id(BlowSide side) => SaddleFight.Of(attack, arms, side).Layer is { } name ? ids.GetValueOrDefault(name) : 0;
                var blow = SaddleFight.Of(attack, arms);
                var ahead = Id(BlowSide.Ahead);
                // Without its swing it is the game's own, standing up; one that has none leaves them seated.
                if (blow.Layer is not null && ahead == 0) continue;
                uint left = Id(BlowSide.Left), right = Id(BlowSide.Right);
                uint Between(BlowSide side) => SaddleFight.Of(attack, arms, side).Layer is { } name && SaddleFight.Between(name) is { } other ? ids.GetValueOrDefault(other) : 0;
                var strike = new Strike(ahead, left != 0 ? left : ahead, right != 0 ? right : ahead, marks.Length == 0 ? 0 : marks[i % marks.Length],
                    Enum.GetValues<BlowSide>().Max(s => SaddleFight.Of(attack, arms, s).Lasts), blow.Held, (Between(BlowSide.Ahead), Between(BlowSide.Left), Between(BlowSide.Right)));
                foreach (var n in known) all.TryAdd((n, arms), strike);
            }
        }
        return all.ToFrozenDictionary();
    }

    /// <summary>All attacks that leave a rider in the saddle.</summary>
    internal IEnumerable<uint> Actions => _all.Keys.Select(k => k.Item1).Distinct();

    /// <summary>What they make of this attack, or null: it is none, or none of ours is live for it.</summary>
    internal Strike? Of(uint action, AimArms arms) => _all.TryGetValue((action, arms), out var strike) || _all.TryGetValue((action, AimArms.None), out strike) ? strike : null;

    /// <summary>The side they look to, by the turn at the waist that would go there (<see cref="AimSeat.Turned"/>).</summary>
    internal BlowSide SideOf(uint turn) => _sides.GetValueOrDefault(turn);
}
