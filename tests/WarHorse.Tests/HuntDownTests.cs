// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>She lies there: each hunter sees what they themselves can do with her. Whoever has a dragon already can't climb on.</summary>
public sealed class HuntDownTests
{
    private const double Step = 1 / 30.0;
    private static readonly EntityId Ada = FakeHunt.Ada, Bo = FakeHunt.Bo;
    private static readonly Vector3 Seat = new(0, 3, 2), Beside = new(3, 0, 2), Away = new(60, 0, 0);

    /// <summary>What is on their screens, and beside her.</summary>
    private sealed class Screens : IDownScreens
    {
        internal readonly Dictionary<EntityId, HuntDownView> Reads = [];
        internal readonly List<(EntityId Who, HuntDownView What)> Told = [];
        internal readonly List<bool> Prompted = [];
        internal bool Prompt;
        internal bool Works = true;

        public void Tells(EntityId hunter, HuntDownView view)
        {
            Reads[hunter] = view;
            Told.Add((hunter, view));
        }

        public bool Prompts(bool on)
        {
            Prompted.Add(on);
            if (on && !Works) return false;
            Prompt = on;
            return true;
        }
    }

    private sealed class Lying
    {
        internal readonly Screens On = new();
        internal readonly HashSet<EntityId> Full = [];
        internal readonly Dictionary<EntityId, Vector3> Here = [];
        private readonly HuntDownFor _for;
        private readonly HuntOffer _offer;
        internal double Left = HuntNumbers.MayActFor;

        internal Lying(bool dies = true)
        {
            _for = new(On);
            _offer = new(static _ => { }, dies ? static _ => { } : null, Seat, new(0, 1, 9), Full.Contains);
        }

        internal Lying Steps(int steps = 1)
        {
            for (; steps > 0; steps--, Left -= Step) _for.Step(Left, _offer, Here.Select(h => (h.Key, h.Value)));
            return this;
        }

        internal void Ends() => _for.Ends();

        /// <summary>What the signs on their screen say.</summary>
        internal string[] Signs(EntityId who) => [.. DownSigns.Of(On.Reads[who] with { Head = new(0, 1, 9), Seat = new(0, 3, 2) }).Select(s => s.Key)];
    }

    [Fact]
    public void OfHerTwoPromptsOnlyClimbingGivesWay()
    {
        Assert.False(LiveDown.Options(OfferVerbs.Use, HuntNumbers.FinishWithin, canFinish: true).LowPriority);
        Assert.True(LiveDown.Options(OfferVerbs.Sit, HuntNumbers.OffersWithin, canFinish: true).LowPriority);
        Assert.False(LiveDown.Options(OfferVerbs.Sit, HuntNumbers.OffersWithin, canFinish: false).LowPriority);
    }

    /// <summary>A stone or a fern beside her head has the key: taking it up counts as the prompt they stand at. Nothing else that has a key of its own does.</summary>
    [Fact]
    public void APebbleTakenUpAtHerHeadCountsAsHerPrompt()
    {
        WorldPosition head = new(4000, 800, 3000), neck = new(4002.5, 800, 3000);
        bool? At(double x, double y = 799.6) => LiveDown.WouldFinish(new(x, y, 3000), [head], [neck]);
        Assert.Equal((true, true, null, false, false, null), (At(4000), At(3998.9), At(3998.7), At(4001.4), At(4003.6), At(4003.8)));
        // Under a ledge or on top of one it isn't there.
        Assert.Null(At(4000, 798.5));
        // Both within reach: the same one as in the game's own choice.
        Assert.True(LiveDown.WouldFinish(new(4001, 800, 3000), [head], [new(4001, 800, 3000)]));
        Assert.Null(LiveDown.WouldFinish(head, [], []));
        EntityId pebble = new(70), hers = new(71), bait = new(72);
        EntityId[] prompted = [hers, bait];
        Assert.All(Enum.GetValues<InteractionKinds>(), kind => Assert.Equal(kind == InteractionKinds.Other, LiveDown.IsSmall(pebble, kind, sent: false, prompted)));
        // A mod that gathers for them has sent it: they pressed nothing.
        Assert.False(LiveDown.IsSmall(pebble, InteractionKinds.Other, sent: true, prompted));
        // Her own prompt, and any other of a mod's beside her head: that press has its own answer.
        Assert.All(prompted, thing => Assert.False(LiveDown.IsSmall(thing, InteractionKinds.Other, sent: false, prompted)));
    }

    [Fact]
    public void AChangeOfOfferReinstatesTheNeckAndUpdatesEverySign()
    {
        Screens screens = new();
        HuntDownFor down = new(screens);
        HuntOffer offer = new(static _ => { }, static _ => { }, Seat, new(0, 1, 9), static _ => false);
        down.Step(5, offer, [(Ada, Beside)]);
        Assert.True(screens.Prompt && screens.Reads[Ada].Dies);
        screens.Prompt = false; // LiveDown removes the old things when replacing the offer
        down.Step(5 - Step, offer with { Finishes = null }, [(Ada, Beside)]);
        Assert.True(screens.Prompt);
        Assert.False(screens.Reads[Ada].Dies);
    }

    /// <summary>Two of them, and only one has a dragon at home.</summary>
    [Fact]
    public void EachReadsWhatTheyThemselvesCanDo()
    {
        var lies = new Lying { Full = { Ada }, Here = { [Ada] = Beside, [Bo] = Beside } }.Steps();
        Assert.Equal((true, true), (lies.On.Reads[Ada].Full, lies.On.Reads[Ada].Dies));
        Assert.Equal((false, true), (lies.On.Reads[Bo].Full, lies.On.Reads[Bo].Dies));
        Assert.Equal(["prompt/finish-it"], lies.Signs(Ada));
        Assert.Equal(["prompt/finish-it", "prompt/climb-on"], lies.Signs(Bo));
        // There is one prompt for all of them, and Bo needs it.
        Assert.True(lies.On.Prompt);
        // For Bo all is as if Ada weren't there.
        var alone = new Lying { Here = { [Bo] = Beside } }.Steps(90);
        lies.Steps(89);
        Assert.Equal(alone.On.Told, lies.On.Told.Where(t => t.Who == Bo));
        Assert.Equal([true], lies.On.Prompted);
        Assert.Equal(["prompt/climb-on"], new Lying(dies: false) { Here = { [Ada] = Beside } }.Steps().Signs(Ada));
    }

    /// <summary>They set theirs free while she lies there, or get one: in the same step it is another line, another sign and another prompt.</summary>
    [Fact]
    public void WhoeverSetsTheirsFreeMayClimbOnAtOnce()
    {
        var lies = new Lying { Full = { Ada }, Here = { [Ada] = Beside } }.Steps(10);
        Assert.Single(lies.On.Told);
        Assert.Equal(["prompt/finish-it"], lies.Signs(Ada));
        Assert.False(lies.On.Prompt);
        lies.Full.Clear();
        lies.Steps();
        Assert.Equal((2, false, true), (lies.On.Told.Count, lies.On.Reads[Ada].Full, lies.On.Prompt));
        Assert.Equal(["prompt/finish-it", "prompt/climb-on"], lies.Signs(Ada));
        lies.Full.Add(Ada);
        lies.Steps();
        Assert.Equal((3, true, false), (lies.On.Told.Count, lies.On.Reads[Ada].Full, lies.On.Prompt));
        Assert.Equal(["prompt/finish-it"], lies.Signs(Ada));
    }

    /// <summary>With nobody about who may climb on there is no prompt that asks somebody to who can't. Whoever may never sees it come or go: the game shows it up to 14 m from her middle.</summary>
    [Fact]
    public void ThePromptIsThereForThoseWhoMayClimbOn()
    {
        var lies = new Lying { Full = { Ada }, Here = { [Ada] = Beside, [Bo] = Away } }.Steps(5);
        Assert.False(lies.On.Prompt);
        // Bo has their line and their sign all the same.
        Assert.Contains("prompt/climb-on", lies.Signs(Bo));
        Assert.True(HuntDownFor.PromptsFrom > HuntNumbers.OffersWithin + 6 + DragonMeasures.Seat.Length());
        lies.Here[Bo] = Seat + Vector3.UnitX * (HuntDownFor.PromptsFrom - 0.1f);
        Assert.True(lies.Steps().On.Prompt);
        // To and fro at the border it stays as it is.
        lies.Here[Bo] = Seat + Vector3.UnitX * (HuntDownFor.PromptsUntil - 0.1f);
        Assert.True(lies.Steps().On.Prompt);
        lies.Here[Bo] = Away;
        Assert.False(lies.Steps(3).On.Prompt);
        Assert.Equal([true, false], lies.On.Prompted);
        // Refused once, it is asked for again.
        (lies.On.Works, lies.Here[Bo]) = (false, Beside);
        Assert.False(lies.Steps(2).On.Prompt);
        lies.On.Works = true;
        Assert.True(lies.Steps().On.Prompt);
    }

    [Fact]
    public void TheSecondsAreSaidOnceASecondAndGoFromEveryScreen()
    {
        var lies = new Lying { Here = { [Ada] = Beside } }.Steps(30 * 5);
        Assert.InRange(lies.On.Told.Count, 5, 6);
        // Somebody who comes later doesn't wait for the next one.
        lies.Here[Bo] = Away;
        lies.Steps();
        Assert.Equal(Bo, lies.On.Told[^1].Who);
        Assert.InRange(lies.On.Reads[Bo].Left, lies.Left, lies.Left + 2 * Step);
        // Also from the screen of who has walked off meanwhile.
        lies.Here.Remove(Ada);
        lies.Steps().Ends();
        Assert.All(new[] { Ada, Bo }, one => Assert.Equal(default, lies.On.Reads[one]));
        var told = lies.On.Told.Count;
        lies.Ends();
        Assert.Equal(told, lies.On.Told.Count);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public void TheirGameHearsBoth(bool dies, bool full)
    {
        WorldPosition head = new(1234.5, 87.25, -4321.75), seat = new(1230, 88.5, -4319);
        foreach (var (last, at, on) in new (bool, WorldPosition?, WorldPosition?)[] { (false, null, null), (true, head, seat), (false, null, seat), (true, head, null) })
        {
            var writer = new NetWriter();
            HuntDownView said = new(27.5, 30, dies, full, last, at, on);
            said.Encode(writer);
            var reader = new NetReader(writer.ToArray());
            Assert.Equal(said, HuntDownView.Decode(ref reader));
        }
    }

    /// <summary>For the last time she lies there longer, and their screens say both.</summary>
    [Fact]
    public void TheLastTimeIsSaidToEverybody()
    {
        var screens = new Screens();
        new HuntDownFor(screens).Step(58, new(static _ => { }, null, Seat, new(0, 1, 9), static _ => false) { Of = HuntNumbers.AgainFor, Last = true }, [(Ada, Beside), (Bo, new(0, 250, 90))]);
        Assert.All(new[] { Ada, Bo }, one => Assert.Equal(new(58, 60, false, false, true), screens.Reads[one]));
    }
}
