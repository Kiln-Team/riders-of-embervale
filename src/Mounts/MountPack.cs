// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;

namespace WarHorse;

/// <summary>One selected, required dependent. Kiln supplies its view in both the boot and runtime instances.</summary>
internal sealed record PackFiles(string Id, string Name, string Version, Func<string, bool> Has, Func<string, byte[]> Read)
{
    internal T Json<T>(string path) => JsonSerializer.Deserialize<T>(Read(path), Options)
        ?? throw new MountFileException($"{Id}/{path} is empty");
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, AllowDuplicateProperties = false };
}

/// <summary>Only a dependent with riders.json brings animals. No scan of installation folders or disabled packages.</summary>
internal sealed record MountPack(PackFiles Source, string[] Mounts, string[] Effects, string[] Sounds)
{
    internal sealed class NeedsUpdate(string name) : Exception(Texts.Local("pack/update", name));

    internal const string File = "riders.json";
    private sealed record Description(int Pack, string[] Mounts, string[]? Effects, string[]? Sounds);

    internal static MountPack? Read(PackFiles source)
    {
        if (!source.Has(File)) return null;
        var d = source.Json<Description>(File);
        if (d.Pack != 1) throw new NeedsUpdate(source.Name);
        if (d.Mounts is not { Length: > 0 } || d.Mounts.Any(k => string.IsNullOrEmpty(k) || k.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))))
            throw new MountFileException("riders.json needs a list of mount keys");
        return new(source, d.Mounts, d.Effects ?? [], d.Sounds ?? []);
    }
}
