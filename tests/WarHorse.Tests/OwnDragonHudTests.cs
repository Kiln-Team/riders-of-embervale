// SPDX-License-Identifier: MIT
// What a rider sees of their own dragon, and what their game and the server tell each other.
using System.Numerics;
using Kiln;
using Xunit;
using static WarHorse.Tests.WildHudTests;

namespace WarHorse.Tests;

public sealed class OwnDragonHudTests
{
    private static readonly Dictionary<RideAction, string?> Keyboard = new()
    {
        [RideAction.Sprint] = "Shift", [RideAction.Jump] = "Space", [RideAction.Sneak] = "Ctrl",
        [RideAction.Forward] = "Z", [RideAction.Left] = "Q", [RideAction.Back] = "S", [RideAction.Right] = "D",
    };

    [Fact]
    public void WhatTheyTellEachOtherArrivesAsItWas()
    {
        foreach (var phase in Enum.GetValues<OwnDragonShows>())
            foreach (var spent in new[] { false, true })
            {
                var view = new OwnDragonView { Phase = phase, Stamina = 77, Spent = spent, Burns = !spent, Charges = spent, Learns = spent };
                Assert.Equal(view, Over<OwnDragonView>(view));
            }
        foreach (var mark in Enum.GetValues<OwnMark>()) Assert.Equal(mark, Over(new OwnDragonView { Phase = OwnDragonShows.Flies, Mark = mark }).Mark);
        foreach (var landing in Enum.GetValues<OwnLanding>()) Assert.Equal(landing, Over(new OwnDragonView { Phase = OwnDragonShows.Flies, Landing = landing }).Landing);
        foreach (var moves in new[] { OwnMoves.None, OwnMoves.Gust, OwnMoves.Ground }) Assert.Equal(moves, Over(new OwnDragonView { Phase = OwnDragonShows.Stands, Moves = moves }).Moves);
        foreach (var word in Enum.GetValues<OwnWord>()) Assert.Equal(new OwnDragonWord(word), Over<OwnDragonWord>(new OwnDragonWord(word)));
    }

    private static T Over<T>(T said) where T : INetMessage<T>
    {
        var w = new NetWriter();
        said.Encode(w);
        NetReader r = new(w.ToArray());
        return T.Decode(ref r);
    }

    /// <summary>One line over her breath with the player's own key in it, and over the keys while those are there: Sneak to land, and once she does, Jump to fly on.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheySeeWhichKeyLandsHer(string language)
    {
        var painter = new OwnDragonPainter(key => Texts.Get(language, key));
        foreach (var (landing, words) in new[] { (OwnLanding.None, 0), (OwnLanding.Can, 2), (OwnLanding.Lands, 3), (OwnLanding.Looks, 1), (OwnLanding.Dives, 3) })
            foreach (var after in new[] { 0.6, 4, 30 })
            {
                var model = new OwnDragonModel();
                for (var t = 0.0; t < after; t += 0.05) model.Step(new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255, Landing = landing, Learns = true }, 0.05);
                var pen = new Pen();
                if (model.Landing > 0) painter.Landing(pen, model, action => Keyboard.GetValueOrDefault(action));
                var said = pen.All.Where(d => d.Kind == "words").ToList();
                // While the other keys are there this one is too, from any height.
                Assert.Equal(words == 0 && model.Keys > 0 ? 2 : words, said.Count);
                if (said.Count == 0) continue;
                Assert.Equal(landing is OwnLanding.None or OwnLanding.Can, said.Any(w => w.Words == "Ctrl"));
                Assert.Equal(landing is OwnLanding.Lands or OwnLanding.Dives, said.Any(w => w.Words == "Space"));
                // Whose keys nobody knows yet reads their names.
                pen = new Pen();
                painter.Landing(pen, model, _ => null);
                Assert.Equal(landing != OwnLanding.Looks, pen.All.Any(w => w.Words == Texts.Get(language, landing is OwnLanding.Lands or OwnLanding.Dives ? "key/jump" : "key/sneak-only")));
                Assert.DoesNotContain(said, w => w.Words!.Contains("own-dragon", StringComparison.Ordinal));
                // Neither over her breath nor over the keys.
                Assert.All(pen.All, d => Assert.True(d.At.Y + d.At.Height <= 0));
                var bottom = -OwnDragonPainter.KeysOver;
                if (model.Keys > 0) Assert.All(pen.All, d => Assert.True(d.At.Y + d.At.Height <= bottom - OwnDragonPainter.KeysHeight));
            }
    }

    /// <summary>In the middle and nowhere else, as they know it from the game's bow; closed and red round a creature, wide and amber before a wall, pale where the fire doesn't get.</summary>
    [Fact]
    public void TheMarkSaysWhatBurns()
    {
        Assert.Empty(Marked(OwnMark.None));
        var ground = Marked(OwnMark.Ground);
        Assert.Equal(10, ground.Count);
        Assert.Equal(960, ground.Average(b => b.At.X + b.At.Width / 2), 2);
        Assert.Equal(540, ground.Average(b => b.At.Y + b.At.Height / 2), 2);
        Assert.All(ground, b => Assert.True(Math.Abs(b.At.X + b.At.Width / 2 - 960) < OwnDragonPainter.MarkSize / 2 && Math.Abs(b.At.Y + b.At.Height / 2 - 540) < OwnDragonPainter.MarkSize / 2));
        var (creature, wall, far) = (Marked(OwnMark.Creature), Marked(OwnMark.Wall), Marked(OwnMark.Hidden));
        Assert.True(Gap(creature) < Gap(ground) && Gap(ground) < Gap(wall));
        Assert.Equal(3, new[] { ground, creature, wall }.Select(m => m[^1].Color).Distinct().Count());
        Assert.Equal(Gap(ground), Gap(far), 2);
        Assert.True(far[^1].Alpha < ground[^1].Alpha * 0.6);

        static double Gap(List<Drawn> all) => all[^1].At.X - 960;
        static List<Drawn> Marked(OwnMark mark)
        {
            var model = new OwnDragonModel();
            for (var i = 0; i < 20; i++) model.Step(new OwnDragonView { Phase = OwnDragonShows.Flies, Mark = mark }, 0.05);
            var pen = new Pen();
            if (model.Mark > 0) new OwnDragonPainter(k => k).Mark(pen, model, 960, 540);
            return pen.All;
        }
    }

    [Fact]
    public void TheMarkGoesOverAndDoesntFlicker()
    {
        var model = new OwnDragonModel();
        void Say(OwnMark mark) => model.Step(new OwnDragonView { Phase = OwnDragonShows.Flies, Mark = mark }, 1 / 60.0);
        for (var i = 0; i < 30; i++) Say(OwnMark.Ground);
        // For one picture somebody was in it.
        Say(OwnMark.Creature);
        Assert.InRange(model.Creature, 0.01, 0.2);
        for (var i = 0; i < 12; i++) Say(OwnMark.Ground);
        Assert.Equal((0.0, 1.0), (model.Creature, model.Mark));
        for (var i = 0; i < 12; i++) Say(OwnMark.None);
        Assert.Equal(0, model.Mark);
    }

    [Fact]
    public void TheKeysStandThereInTheFirstMomentsOnly()
    {
        var model = new OwnDragonModel();
        var said = new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255, Learns = true };
        Assert.False(model.Showing);
        void Steps(double seconds, OwnDragonView view)
        {
            for (var t = 0.0; t < seconds; t += 0.05) model.Step(view, 0.05);
        }

        Steps(0.6, said);
        Assert.Equal((1.0, 0.0), (model.Alpha, model.Keys));
        Steps(3, said);
        Assert.Equal(1, model.Keys);
        Steps(OwnDragonModel.KeysFor, said);
        Assert.Equal((1.0, 0.0), (model.Alpha, model.Keys));
        Steps(0.4, said with { Burns = true });
        Assert.Equal(1, model.Glow);
        // It fades with what it showed last, and the next flight begins at once with its own.
        Steps(0.2, OwnDragonView.Nothing);
        Assert.InRange(model.Alpha, 0.1, 0.9);
        Assert.InRange(model.Breath.Fill, 0.98, 1);
        Steps(1, OwnDragonView.Nothing);
        Assert.False(model.Showing);
        model.Step(said with { Stamina = 51 }, 0.05);
        Assert.InRange(model.Breath.Fill, 0.19, 0.21);
        // Who has flown her often enough reads nothing.
        Steps(1, OwnDragonView.Nothing);
        Steps(4, said with { Learns = false });
        Assert.Equal((1.0, 0.0, 0.0), (model.Alpha, model.Keys, model.Landing));
        // Whatever a frame says of its length.
        foreach (var odd in new[] { double.NaN, -1, 1e9 }) model.Step(said, odd);
        Assert.InRange(model.Alpha, 0, 1);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void EverythingFitsInEachLanguage(string language)
    {
        var painter = new OwnDragonPainter(key => Texts.Get(language, key));
        foreach (var (known, shows) in new[] { (true, OwnDragonShows.Flies), (false, OwnDragonShows.Flies), (true, OwnDragonShows.Stands), (false, OwnDragonShows.Stands) })
        {
            string? Named(RideAction action) => known ? Keyboard.GetValueOrDefault(action) : null;
            var rows = painter.Rows(Named, shows);
            Assert.Equal(shows == OwnDragonShows.Flies ? 8 : 6, rows.Count);
            Assert.All(rows, r => Assert.DoesNotContain("/", r.Does + string.Concat(r.Keys.Select(k => k.Says)), StringComparison.Ordinal));
            // Their own keys, not those the game comes with; and looking and the attack are no keys anybody can know.
            Assert.Equal(known, rows.Any(r => r.Keys.Any(k => k is { Says: "Z", Known: true })));
            Assert.DoesNotContain(rows, r => r.Keys.Any(k => k.Says is "W" or "A"));
            var pen = new Pen();
            painter.Keys(pen, OwnDragonPanel.SampleModel(shows: shows), Named);
            var words = pen.All.Where(d => d.Kind == "words").ToList();
            Assert.Equal(rows.Sum(r => 1 + r.Keys.Count + (r.Together ? 1 : 0)), words.Count);
            Inside(pen, OwnDragonPainter.KeysWidth, OwnDragonPainter.KeysHeight);
            foreach (var one in words)
            {
                // Smaller for a long language, but to be read.
                Assert.True(one.Size >= 11, $"{language}: \"{one.Words}\" is {one.Size:0.0} high");
                Assert.DoesNotContain(words, other => other != one && one.At.X < other.At.X + other.At.Width && other.At.X < one.At.X + one.At.Width && one.At.Y < other.At.Y + other.At.Height - 3 && other.At.Y < one.At.Y + one.At.Height - 3);
            }
        }
        foreach (var spent in new[] { false, true })
        {
            var pen = new Pen();
            painter.Breath(pen, OwnDragonPanel.SampleModel(0.5, burns: !spent, spent: spent));
            Inside(pen, OwnDragonPainter.BreathWidth, OwnDragonPainter.BreathHeight);
            var words = pen.All.Where(d => d.Kind == "words").ToList();
            Assert.Equal(spent ? 2 : 1, words.Count);
            if (spent) Assert.True(words[0].At.X + words[0].At.Width + 8 < words[1].At.X, language);
        }

        void Inside(Pen pen, float wide, float high) => Assert.All(pen.All, d => Assert.True(d.At.X >= -0.01 && d.At.Y >= -0.01 && d.At.X + d.At.Width <= wide + 0.01 && d.At.Y + d.At.Height <= high + 0.01, $"{language}: {d}"));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheDragonLessonFollowsTheServersBarrelRollRule(string language)
    {
        var painter = new OwnDragonPainter(key => Texts.Get(language, key));
        var twiceText = Texts.Get(language, "own-dragon/roll");
        var dodgeText = Texts.Get(language, "own-dragon/roll-dodge");
        var dodgeButton = Texts.Get(language, "key/dodge");
        Assert.DoesNotContain("own-dragon/", dodgeText, StringComparison.Ordinal);

        (string Name, Func<RideAction, string?> Named, string? DodgeCap)[] boards =
        [
            ("learned dodge", a => a == RideAction.Dodge ? "Alt" : Keyboard.GetValueOrDefault(a), "Alt"),
            ("unlearned dodge", a => Keyboard.GetValueOrDefault(a), null),
            ("gamepad", _ => null, null),
            ("long keys", a => a switch { RideAction.Sprint => "NumpadMultiply", RideAction.Jump => "BrowserForward", RideAction.Forward => "NumpadSubtract", RideAction.Left => "ContextMenu", _ => "PageDown" }, "PageDown"),
        ];

        foreach (var roll in Enum.GetValues<BarrelRoll>())
        {
            foreach (var (board, named, dodgeCap) in boards)
            {
                var rows = painter.Rows(named, OwnDragonShows.Flies, roll: roll);
                Assert.Equal(roll == BarrelRoll.Off ? 7 : 8, rows.Count);
                Assert.All(rows, r => Assert.DoesNotContain("/", r.Does + string.Concat(r.Keys.Select(k => k.Says)), StringComparison.Ordinal));

                if (roll is BarrelRoll.Both or BarrelRoll.DoubleTap)
                {
                    var row = Assert.Single(rows, r => r.Does == twiceText);
                    Assert.DoesNotContain(rows, r => r.Does == dodgeText);
                    if (named(RideAction.Left) is { } left && named(RideAction.Right) is { } right)
                        Assert.Equal([new OwnKey(left, true), new OwnKey(right, true)], row.Keys);
                    else
                        Assert.Equal([new OwnKey(Texts.Get(language, "key/side"), false)], row.Keys);
                }
                else if (roll == BarrelRoll.DodgeRoll)
                {
                    var row = Assert.Single(rows, r => r.Does == dodgeText);
                    Assert.DoesNotContain(rows, r => r.Does == twiceText);
                    Assert.Equal([dodgeCap is not null ? new OwnKey(dodgeCap, true) : new OwnKey(dodgeButton, false)], row.Keys);
                }
                else
                {
                    Assert.DoesNotContain(rows, r => r.Does == twiceText || r.Does == dodgeText);
                }

                // On the ground there is no roll in any mode.
                var ground = painter.Rows(named, OwnDragonShows.Stands, roll: roll);
                Assert.Equal(6, ground.Count);
                Assert.DoesNotContain(ground, r => r.Does == twiceText || r.Does == dodgeText);

                var pen = new Pen();
                painter.Keys(pen, OwnDragonPanel.SampleModel(shows: OwnDragonShows.Flies), named, roll);
                var words = pen.All.Where(d => d.Kind == "words").ToList();
                Assert.Equal(rows.Sum(r => 1 + r.Keys.Count + (r.Together ? 1 : 0)), words.Count);
                Assert.All(pen.All, d => Assert.True(d.At.X >= -0.01 && d.At.Y >= -0.01 && d.At.X + d.At.Width <= OwnDragonPainter.KeysWidth + 0.01 && d.At.Y + d.At.Height <= OwnDragonPainter.KeysHeight + 0.01, $"{language} {roll} {board}: {d}"));
                foreach (var one in words)
                {
                    Assert.True(one.Size >= 11, $"{language} {roll} {board}: \"{one.Words}\" is {one.Size:0.0} high");
                    Assert.DoesNotContain(words, other => other != one && one.At.X < other.At.X + other.At.Width && other.At.X < one.At.X + one.At.Width && one.At.Y < other.At.Y + other.At.Height - 3 && other.At.Y < one.At.Y + one.At.Height - 3);
                }
            }
        }

        // OwnDragonPanel follows live changes to the server's BarrelRoll setting.
        var rule = BarrelRoll.Both;
        var panel = new OwnDragonPanel(_ => { }, new KeyLearner(), barrelRoll: () => rule);
        panel.Receive(new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255, Learns = true });
        for (var t = 0.0; t < 3; t += 0.05) panel.StepHud(0.05);

        List<string> Painted(BarrelRoll next)
        {
            rule = next;
            var pen = new Pen();
            panel.PaintKeys(pen);
            return [.. pen.All.Where(d => d.Kind == "words").Select(d => d.Words)];
        }

        var enTwice = Texts.Get("en", "own-dragon/roll");
        var enDodge = Texts.Get("en", "own-dragon/roll-dodge");
        Assert.Contains(enTwice, Painted(BarrelRoll.Both));
        Assert.Contains(enTwice, Painted(BarrelRoll.DoubleTap));
        var dodgeWords = Painted(BarrelRoll.DodgeRoll);
        Assert.Contains(enDodge, dodgeWords);
        Assert.DoesNotContain(enTwice, dodgeWords);
        var offWords = Painted(BarrelRoll.Off);
        Assert.DoesNotContain(enTwice, offWords);
        Assert.DoesNotContain(enDodge, offWords);
    }

    [Fact]
    public void HerBreathTurnsToFireWhileSheBurns()
    {
        var painter = new OwnDragonPainter(key => Texts.Get("en", key));
        uint[] Bar(OwnDragonModel model)
        {
            var pen = new Pen();
            painter.Breath(pen, model);
            return [.. pen.All.Where(d => d.Kind == "fill").Skip(1).Select(d => d.Color)];
        }

        var (calm, burns, spent) = (Bar(OwnDragonPanel.SampleModel(0.5)), Bar(OwnDragonPanel.SampleModel(0.5, burns: true)), Bar(OwnDragonPanel.SampleModel(0.5, spent: true)));
        Assert.Equal(32, calm.Length);
        Assert.Empty(calm.Intersect(burns));
        Assert.Single(spent.Distinct());
        Assert.Empty(Bar(OwnDragonPanel.SampleModel(0)));
    }

    /// <summary>The panel in the player's game asks nothing of it before she is there, and then says each press once.</summary>
    [Fact]
    public void TheKeyBelongsToHerOnlyWhileTheyFlyHer()
    {
        List<OwnWord> said = [];
        var panel = new OwnDragonPanel(word => said.Add(word.Word), new KeyLearner());
        Assert.False(panel.Step(true, true));
        Assert.Empty(said);
        panel.Receive(new() { Phase = OwnDragonShows.Asks });
        Assert.Equal([OwnWord.Ready], said);
        Assert.False(panel.Step(true, true));
        panel.Receive(new() { Phase = OwnDragonShows.Flies, Stamina = 255 });
        // Both down is one word, whichever came first: held since before she was there it is none.
        foreach (var (aims, fires) in new[] { (true, true), (true, false), (true, true), (true, true), (false, true), (false, false), (false, true), (true, true) }) Assert.True(panel.Step(aims, fires));
        Assert.Equal([OwnWord.Ready, OwnWord.Aims, OwnWord.Fires, OwnWord.Rests, OwnWord.Stops, OwnWord.Aims, OwnWord.Fires], said);
        // She is gone while the key is still down, and the other one is let go of meanwhile: she hears that, and the next time it counts anew.
        panel.Receive(OwnDragonView.Nothing);
        Assert.False(panel.Step(true, false));
        panel.Receive(new() { Phase = OwnDragonShows.Flies, Stamina = 255 });
        Assert.True(panel.Step(true, false));
        Assert.Equal(OwnWord.Aims, said[^1]);
        Assert.Equal([OwnWord.Stops, OwnWord.Aims], said[7..]);
        // Nothing heard of her for a moment, and both let go of meanwhile: she hears that, or she would burn on by herself.
        panel.Step(true, true);
        panel.Receive(OwnDragonView.Nothing);
        Assert.False(panel.Step(false, false));
        Assert.Equal([OwnWord.Fires, OwnWord.Stops, OwnWord.Rests], said[9..]);
        panel.Forget();
        Assert.False(panel.Step(false, false));
        Assert.Equal(12, said.Count);
    }
    /// <summary>The game reads no keys while the map, the chat or another window is open: she hears that once, and not of a stutter; and the key that is still down afterwards is a new press.</summary>
    [Fact]
    public void WhenNobodyReadsTheirKeysSheHearsIt()
    {
        List<OwnWord> said = [];
        var panel = new OwnDragonPanel(word => said.Add(word.Word), new KeyLearner());
        var now = 1_000_000L;
        void Waits(int steps, int each = 16, Action? reads = null)
        {
            for (var i = 0; i < steps; i++)
            {
                reads?.Invoke();
                panel.Waits(now += each);
            }
        }
        panel.Receive(new() { Phase = OwnDragonShows.Stands, Stamina = 255 });
        Waits(100, reads: () => panel.Step(false, false));
        Waits(100);
        Assert.Empty(said);
        Waits(100, reads: () => panel.Step(true, false));
        Assert.Equal([OwnWord.Aims], said);
        // Two seconds without a picture, and then many steps at once.
        Waits(1, 2000);
        Waits(30, 0);
        Assert.Equal([OwnWord.Aims], said);
        Waits(10, reads: () => panel.Step(true, false));
        Waits(200);
        Assert.Equal([OwnWord.Aims, OwnWord.Breaks], said);
        // Shut again: let go of meanwhile, that is nothing. Or still down.
        Waits(10, reads: () => panel.Step(false, false));
        Assert.Equal(2, said.Count);
        Waits(10, reads: () => panel.Step(true, false));
        Waits(10, reads: () => panel.Step(true, true));
        Waits(10, reads: () => panel.Step(false, true));
        Waits(200);
        Assert.Equal([OwnWord.Aims, OwnWord.Fires, OwnWord.Rests, OwnWord.Breaks], said[2..]);
        // The one that burns was never let go of, and the one that aims comes to it: both are down, that is a press. Both still down when the map is shut are none, until they press again.
        Waits(10, reads: () => panel.Step(true, true));
        Assert.Equal([OwnWord.Aims, OwnWord.Fires], said[6..]);
        Waits(200);
        Waits(10, reads: () => panel.Step(true, true));
        Assert.Equal([OwnWord.Breaks, OwnWord.Aims], said[8..]);
        Waits(10, reads: () => panel.Step(true, false));
        Waits(10, reads: () => panel.Step(true, true));
        Assert.Equal([OwnWord.Fires], said[10..]);
    }

    /// <summary>Somebody on their dragon, whose game reads their buttons fifty times a second.</summary>
    private sealed class Clicks
    {
        private long _now = 1000;
        internal readonly List<OwnWord> Said = [];
        internal readonly OwnDragonPanel Panel;
        internal Clicks() => Panel = new(word => Said.Add(word.Word), new KeyLearner(), () => _now);

        internal void Hears(OwnDragonShows phase, OwnMoves moves) => Panel.Receive(new() { Phase = phase, Stamina = 255, Moves = moves });
        /// <summary>On the ground, and long enough on her for a click to count.</summary>
        internal static Clicks OnTheGround()
        {
            var one = new Clicks();
            one.Hears(OwnDragonShows.Stands, OwnMoves.Ground);
            one.Holds(false, false, 400);
            Assert.Empty(one.Said);
            return one;
        }

        /// <summary>These buttons are down for so long.</summary>
        internal void Holds(bool right, bool left, int ms = 20)
        {
            for (; ms > 0; ms -= 20)
            {
                _now += 20;
                Panel.Step(right, left);
            }
        }

        /// <summary>So long nobody reads them.</summary>
        internal void Unread(int ms) => _now += ms;
        internal List<OwnWord> Words()
        {
            List<OwnWord> all = [.. Said];
            Said.Clear();
            return all;
        }
    }

    [Fact]
    public void LeftClickWithoutRightClickBitesOnlyWhenBiteIsAvailable()
    {
        var one = Clicks.OnTheGround();
        // As it goes down, not when it is let go of; and whoever holds it gets that one bite and no more.
        one.Holds(false, true);
        Assert.Equal([OwnWord.Bites], one.Words());
        one.Holds(false, true, 3000);
        one.Holds(false, false, 100);
        Assert.Empty(one.Words());
        one.Holds(false, true);
        Assert.Equal([OwnWord.Bites], one.Words());
        one.Holds(false, false);

        // Right click held -> left click fires, never bites; letting go of right click never bites.
        one.Holds(true, false);
        one.Holds(true, true);
        one.Holds(false, true, 400);
        one.Holds(false, false, 400);
        Assert.Equal([OwnWord.Aims, OwnWord.Fires, OwnWord.Rests, OwnWord.Stops], one.Words());
        // Nor letting go of left first, and then of right.
        one.Holds(true, false);
        one.Holds(true, true);
        one.Holds(true, false, 100);
        one.Holds(false, false, 100);
        Assert.Equal([OwnWord.Aims, OwnWord.Fires, OwnWord.Stops, OwnWord.Rests], one.Words());

        // Letting go of right click alone never bites; same-frame swap from right to left never bites, nor both down in one frame.
        one.Holds(true, false);
        one.Holds(false, false);
        one.Holds(true, false);
        one.Holds(false, true, 400);
        one.Holds(false, false);
        one.Holds(true, true);
        one.Holds(false, false);
        Assert.DoesNotContain(OwnWord.Bites, one.Words());

        // In flight without bite: left click does nothing (and still suppresses weapon). Held until she stands it is no bite either.
        foreach (var moves in new[] { OwnMoves.None, OwnMoves.Gust })
        {
            one.Hears(OwnDragonShows.Flies, moves);
            Assert.True(one.Panel.Step(false, false));
            Assert.True(one.Panel.Step(false, true));
            one.Holds(false, false);
            one.Holds(false, true);
            one.Hears(OwnDragonShows.Stands, OwnMoves.Ground);
            one.Holds(false, true, 400);
            one.Holds(false, false);
        }
        Assert.Empty(one.Words());
        // On the ground, but busy.
        one.Hears(OwnDragonShows.Stands, OwnMoves.None);
        one.Holds(false, true);
        one.Hears(OwnDragonShows.Stands, OwnMoves.Ground);
        one.Holds(false, true);
        Assert.Empty(one.Words());
    }

    [Fact]
    public void TheFirstRideHintsDropBiteAsSoonAsSheCannotBite()
    {
        var painter = new OwnDragonPainter(key => key);
        var model = new OwnDragonModel();
        foreach (var (phase, moves) in new[] { (OwnDragonShows.Stands, OwnMoves.Ground), (OwnDragonShows.Stands, OwnMoves.None),
                     (OwnDragonShows.Flies, OwnMoves.Gust), (OwnDragonShows.Flies, OwnMoves.None) })
        {
            for (var i = 0; i < 10; i++) model.Step(new() { Phase = phase, Moves = moves, Learns = true }, 0.25);
            Assert.True(model.Keys > 0);
            var pen = new Pen();
            painter.Keys(pen, model, _ => null);
            Assert.Equal(moves == OwnMoves.Ground, pen.All.Any(item => item.Words == "own-dragon/bite"));
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void MoveSlotsShowOnlyWhatIsPossibleInEachState(string language)
    {
        Assert.Empty(OwnDragonPainter.Slots(OwnMoves.None));
        var hover = OwnDragonPainter.Slots(OwnMoves.Gust);
        Assert.Equal([4], hover.Select(s => s.Slot));
        var ground = OwnDragonPainter.Slots(OwnMoves.Ground);
        Assert.Equal([0, 1, 2, 3, 4], ground.Select(s => s.Slot));

        var pen = new Pen();
        (string? Key, string Name, double Left)[] row = [.. ground.Select(s => (s.Slot == 0 ? Texts.Get(language, s.KeyNameKey!) : MountMovePanel.DefaultKeys[s.Slot - 1], Texts.Get(language, s.NameKey), 0.0))];
        MountMovePanel.Paint(pen, row);
        Assert.InRange(MountMovePanel.Measure(pen, row), 200, 900);
        Assert.DoesNotContain(pen.All.Where(d => d.Kind == "words"), d => d.Words!.Contains("own-dragon", StringComparison.Ordinal));
    }

    /// <summary>Nobody knows at the press that the other button will follow. The bite has begun by then; everything after it is as with the other one first.</summary>
    [Fact]
    public void LeftFirstThenRightBitesAndThenLightsHerFire()
    {
        var one = Clicks.OnTheGround();
        one.Holds(false, true, 60);
        Assert.Equal([OwnWord.Bites], one.Words());
        one.Holds(true, true, 400);
        one.Holds(false, true, 400);
        one.Holds(false, false);
        Assert.Equal([OwnWord.Aims, OwnWord.Fires, OwnWord.Rests, OwnWord.Stops], one.Words());
    }

    [Fact]
    public void AClickThatCrossesOrStartsInAWindowDoesNotBite()
    {
        var one = new Clicks();
        // Held as they get on.
        one.Holds(false, true);
        one.Hears(OwnDragonShows.Stands, OwnMoves.Ground);
        one.Holds(false, true, 400);
        one.Holds(false, false);
        // Nobody has read their buttons for a while, and it is down when somebody does; or down before it, and let go of in between.
        for (var i = 0; i < 30; i++) one.Panel.Waits(1000 + i * 20);
        one.Holds(false, true, 400);
        one.Holds(false, false);
        one.Unread(600);
        one.Holds(false, true, 400);
        one.Holds(false, false);
        Assert.Empty(one.Words());
        one.Holds(false, true);
        Assert.Equal([OwnWord.Bites], one.Words());
        for (var i = 0; i < 30; i++) one.Panel.Waits(2000 + i * 20);
        one.Holds(false, false);
        Assert.Empty(one.Words());
    }

    /// <summary>A window that has only just gone, however short it was there: the click that shut it may come a moment later. As long as the other moves' keys wait, and no longer.</summary>
    [Theory]
    [InlineData(100, false)]
    [InlineData(220, false)]
    [InlineData(300, true)]
    public void RightAfterAWindowAClickIsNoBite(int after, bool bites)
    {
        foreach (var opens in new Action<Clicks>[] { one => one.Panel.LostClick(), one => one.Unread((int)MountMovePanel.PlayMs) })
        {
            var one = Clicks.OnTheGround();
            opens(one);
            one.Holds(false, false, after);
            one.Holds(false, true, 600);
            Assert.Equal(bites ? [OwnWord.Bites] : [], one.Words());
            // Pressed anew it is one in any case.
            one.Holds(false, false);
            one.Holds(false, true);
            Assert.Equal([OwnWord.Bites], one.Words());
        }
    }

    [Fact]
    public void TurningOffRidingTipsHidesTheDragonLessonWhileKeepingSignals()
    {
        var tips = false;
        var panel = new OwnDragonPanel(_ => { }, new KeyLearner(), showTips: () => tips);
        var painter = new OwnDragonPainter(k => Texts.Get("en", k));
        OwnDragonModel Steps(OwnDragonView view, double seconds, bool aside = false)
        {
            panel.Receive(view);
            OwnDragonModel model = null!;
            for (var t = 0.0; t < seconds - 1e-9; t += 0.05) model = panel.StepHud(0.05, aside);
            return model;
        }
        List<Drawn> ChargeDrawn(OwnDragonModel model)
        {
            var pen = new Pen();
            painter.Charge(pen, model, 960, 540);
            return pen.All;
        }

        // First ride on the ground: breath and moves stay, the riding guide does not appear.
        var ground = new OwnDragonView { Phase = OwnDragonShows.Stands, Stamina = 255, Learns = true, Moves = OwnMoves.Ground };
        var m = Steps(ground, 4);
        Assert.Equal((1.0, 0.0, 0.0, OwnMoves.Ground), (m.Alpha, m.Keys, m.Landing, m.Now.Moves));

        // First ride in the air: neither the large key guide nor the learner high-altitude landing cue appears.
        var flies = new OwnDragonView { Phase = OwnDragonShows.Flies, Stamina = 255, Learns = true, Moves = OwnMoves.Gust };
        m = Steps(flies, 4);
        Assert.Equal((1.0, 0.0, 0.0), (m.Alpha, m.Keys, m.Landing));

        // Real landing and dive signals stay available.
        foreach (var landing in new[] { OwnLanding.Can, OwnLanding.Looks, OwnLanding.Lands, OwnLanding.Dives })
        {
            m = Steps(flies with { Landing = landing }, 0.6);
            Assert.Equal((1.0, landing, 0.0), (m.Landing, m.Lands, m.Keys));
            var pen = new Pen();
            painter.Landing(pen, m, action => Keyboard.GetValueOrDefault(action));
            Assert.Contains(pen.All, d => d.Kind == "words");
        }

        // Combat signals (aim reticle, charge bar, fire glow) stay available; the charge lesson text does not appear.
        m = Steps(flies with { Charges = true, Mark = OwnMark.Creature }, 1.0);
        Assert.Equal((1.0, 1.0, 1.0, 1.0, 0.0), (m.Mark, m.Creature, m.Charge, m.Ready, m.Keys));
        var chargeOff = ChargeDrawn(m);
        Assert.Contains(chargeOff, d => d.Kind == "fill");
        Assert.DoesNotContain(chargeOff, d => d.Kind == "words");
        m = Steps(flies with { Burns = true, Mark = OwnMark.Ground }, 0.5);
        Assert.Equal((1.0, 1.0, 0.0), (m.Glow, m.Mark, m.Keys));

        // Turning tips back on restores the first-ride lessons; turning them off again hides them right away.
        tips = true;
        Steps(ground, 0.2);
        m = Steps(flies with { Charges = true }, 3);
        Assert.Equal((1.0, 1.0, OwnLanding.Can, 1.0), (m.Keys, m.Landing, m.Lands, m.Ready));
        Assert.Contains(ChargeDrawn(m), d => d.Kind == "words");

        tips = false;
        m = Steps(flies with { Charges = true }, 0.05);
        Assert.DoesNotContain(ChargeDrawn(m), d => d.Kind == "words");
        m = Steps(flies with { Charges = true }, 1.0);
        Assert.Equal((0.0, 0.0, 1.0), (m.Keys, m.Landing, m.Charge));

        // Turning tips off while fading out also drops the charge lesson immediately.
        tips = true;
        m = Steps(flies with { Charges = true }, 1.0);
        Assert.Contains(ChargeDrawn(m), d => d.Kind == "words");
        tips = false;
        m = Steps(flies with { Charges = true }, 0.05, aside: true);
        Assert.DoesNotContain(ChargeDrawn(m), d => d.Kind == "words");
    }
}
