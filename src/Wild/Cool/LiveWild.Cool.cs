// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class LiveWild : IDenGround
{
    public bool NearPlace(uint tag, WorldPosition at, double range) => Places.Ready &&
        Places.All.Any(p => p.NameTag == tag && Flat.Of(p.Position).To(Flat.Of(at)) <= range);

    public (Probe Found, WorldPosition At, uint Item) Rock(WorldPosition from, WorldPosition to)
    {
        if (!Capabilities.Is("queries.voxel_ray") || Digs() is not { IsCompletedSuccessfully: true, Result: { Available: true } all })
            return (Probe.Later, default, 0);
        var ray = Queries.RaycastVoxels(from, to);
        if (!ray.Ok && ray.Reason != "OutOfGrid") return (Probe.Later, default, 0);
        if (ray.Hit is not { Distance: > 0 } hit) return (Probe.No, default, 0);
        var cell = hit.Voxel & 255;
        return (Probe.Yes, hit.Position, cell is > 0 and < 128 ? all.Get(cell)?.LootItem.Value ?? 0 : 0);
    }

    public void Hiss(EntityId body, string cue, WorldPosition at, double volume) => HorseSounds.At(cue, at, (float)volume);

    public bool Dusk => Capabilities.Is("kiln.time") && Time.TryGetState(out var now) && !now.IsDay;

    // Water is fuel, even in the ordinary pouch. The similarly named item in the catalog is obsolete.
    public async Task<bool> Pour(EntityId player, CoolLife life)
    {
        try
        {
            if (!Capabilities.Is("kiln.items") || !Items.Fuel.Available || Items.Read(player) is not { Initialized: true } bag) return false;
            var units = checked((int)(Items.Fuel.ReadUnitsPerCharge() ?? Items.Fuel.UnitsPerCharge));
            foreach (var slot in bag.Slots)
            {
                if (!life.Containers.Contains(slot.Item.Value) || slot.ItemEntity.IsNone || Items.Fuel.Read(slot.ItemEntity) is not { } level || level.Units < units) continue;
                var paid = await Items.Fuel.Add(slot.ItemEntity, -units);
                return paid.Ok && paid.Changes.Any(c => c.Container == slot.ItemEntity && c.Before - c.After == units);
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Debug($"Water couldn't be poured: {e.Message}");
        }
        return false;
    }
}
