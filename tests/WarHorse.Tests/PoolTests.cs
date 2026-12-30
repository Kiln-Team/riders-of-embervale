// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The horse's whole way through two pools, step by step, as the code made it before animals could be at home in the water.</summary>
public sealed class PoolTests : IDisposable
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Horse = new(2048);

    private readonly Moments _moments = new();
    private readonly FakeWorld _world = new() { SeatBody = Horse, CanDrive = true, KnowsFeet = true, CanMoveRiders = true };
    private readonly SaddleCoordinator _saddle;
    private readonly List<string> _lines = [];
    private ulong _step;

    public PoolTests()
    {
        _world.Characters[Rider] = Owner;
        _world.Places[Horse] = new(0, 0, 0);
        _world.SetHealth(Horse, 500, 500);
        // A pool with a bed that goes up and down where it is deep, a bank, and a second, shallower one.
        _world.Lake = at => at.Z is > 15 and < 70 ? Math.Max(0, Math.Min(2.2, Math.Min(at.Z - 15, 70 - at.Z) / 4) + (at.Z is > 30 and < 45 ? 0.3 * Math.Sin(at.Z * 3) : 0))
            : at.Z is > 85 and < 110 ? Math.Min(1.5, Math.Min(at.Z - 85, 110 - at.Z) / 2) : at.Z > 150 ? 3 : 0;
        _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!);
        _saddle.Offer(new HorseBody(Horse, Owner, default, "bay"));
    }

    public void Dispose() => _moments.Dispose();

    private static string F(double number) => number.ToString("0.000", CultureInfo.InvariantCulture);

    private void Go(double seconds, float forward = 0, float side = 0, PlayerInputButtons press = 0, bool sprint = false, Func<bool>? until = null)
    {
        for (var i = 0; i < (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
        {
            _step++;
            _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, new Vector2(side, forward), Vector3.UnitZ,
                press | (sprint ? PlayerInputButtons.Sprint : 0), i == 0 ? press : 0, 0);
            _world.Obey(Horse, Dt);
            _saddle.Tick(new SaddleTick(_step, Dt));
            _world.StepMoves();
            _world.SeatAll();
            var (at, order) = (_world.Places[Horse], _world.Driven.Count > 0 ? _world.Driven[^1] : default);
            var seat = _world.Riding.TryGetValue(Rider, out var on) ? $"{F(on.Position.X)} {F(on.Position.Y)} {F(on.Position.Z)}" : "-";
            var shown = _world.Views.Count > 0 && _world.Views[^1].Shown.Count > 0 ? _world.Views[^1].Shown[^1].ToString() : "-";
            _lines.Add($"{_step} {F(at.X)} {F(at.Y)} {F(at.Z)} {F(_world.Yaws.GetValueOrDefault(Horse))} {F(order.Speed)} {F(order.Move.X)} {F(order.Move.Y)} {order.Jump} " +
                $"{(_world.Shows.Count > 0 ? _world.Shows[^1] : Legs.Stand)} {shown} {seat} {(_world.Bends.Count > 0 ? F(_world.Bends[^1]) : "-")} {_moments.Names.Count}");
        }
    }

    [Fact]
    public void TheHorsesWayThroughThePoolsIsWhatItWas()
    {
        _world.Press(Rider, Horse);
        _world.SeatAll();
        Go(1);
        Go(2, 1);
        Go(40, 1, sprint: true, until: () => _world.Places[Horse].Z > 40);
        Go(1, 1, 1);
        Go(1, 1, -1);
        Go(2);
        Go(1, 1, press: PlayerInputButtons.Jump);
        Go(40, 1, sprint: true, until: () => _world.Places[Horse].Z > 84);
        Go(40, 1, until: () => _world.Places[Horse].Z > 115);
        Go(40, 1, sprint: true, until: () => _world.Places[Horse].Z > 144);
        Go(1, 1, press: PlayerInputButtons.Jump, sprint: true);
        Go(3, 1, sprint: true);
        Go(2, -1);
        Assert.True(_world.Places[Horse].Z > 150, "it got to the deep water");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', _lines))))[..16];
        // Until 24 Dec, 2:07 PM: 2247 3A01D3C2F7961CD5. The water's brake is all that changed since (Handling.Swims): with the old one put back into the code of 11 PM it was that value again.
        // Until 29 Dec: 2249 E71D195EDE5CD643. Since then a horse has a momentum of its own on land (handling.momentum).
        Assert.Equal("2240 C7F5DFF3695D9AB8", $"{_lines.Count} {hash}");
    }
}
