// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Both directions, even when the server has no extensions and a client has one.
/// The ordinary Kiln mod list can contain other dependents, and a client-only extra normally just warns.</summary>
internal static class PackJoin
{
    private const string Language = HorseKinds.ModId + ":language";
    private const string Property = HorseKinds.ModId + ":packs";

    internal static void Attach()
    {
        var local = Mounts.Packs.Select(p => p.Source).OrderBy(s => s.Id, StringComparer.Ordinal).ToArray();
        var offer = Offer(local);
        Network.SetHandshakeProperty(Property, () => offer);
        Network.SetHandshakeProperty(Language, Texts.LocalLanguage);
        Events.On<NetClientHandshakeEvent>(e =>
        {
            if (Difference(local, e.Peer.Properties.GetValueOrDefault(Property, ""), Texts.LanguageFor(e.Peer.Properties.GetValueOrDefault(Language))) is not { } line) return;
            e.Refuse = true;
            e.Reason = line;
        });
    }

    // A server without a pack cannot look up its launcher name. Escape punctuation in that field alone.
    internal static string Offer(IEnumerable<PackFiles> packs) =>
        string.Join(',', packs.Select(p => $"{p.Id}@{p.Version}@{Uri.EscapeDataString(p.Name)}"));

    internal static string? Difference(IReadOnlyList<PackFiles> local, string remote, string language = Texts.En)
    {
        var client = remote.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pack in local)
        {
            var other = client.FirstOrDefault(s => s.StartsWith(pack.Id + "@", StringComparison.Ordinal));
            if (other is null) return Texts.Get(language, "pack/install", pack.Name, pack.Id, pack.Version);
            var version = other.Split('@', 3)[1];
            if (version != pack.Version) return Texts.Get(language, "pack/version", pack.Name, pack.Version, version);
        }
        foreach (var extra in client)
        {
            var fields = extra.Split('@', 3);
            if (local.Any(p => p.Id == fields[0])) continue;
            var display = fields.Length == 3 && fields[2].Length > 0 ? Uri.UnescapeDataString(fields[2]) : fields[0];
            return Texts.Get(language, "pack/remove", display);
        }
        return null;
    }
}
