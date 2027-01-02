// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using System.Text;

namespace NetWasm.Hosting.Build.HotReload;

internal sealed class SiteDigestCalculator : ISiteDigestCalculator
{
    // What a build says about a module, which a page reads only as the program starts.
    private static readonly string[] ModuleSuffixes = ["", ".type-symbols", ".method-symbols"];

    // What a build says about a site, which a page reads as it opens a program.
    private static readonly string[] SiteFiles = ["deployment.json", "startup.json"];

    public string Calculate(IReadOnlyList<HotReloadSiteFile> files, IReadOnlyList<HotReloadProgram> programs)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(programs);
        var covered = programs.SelectMany(static program => Covered(program.Module.SitePath)).ToHashSet(StringComparer.Ordinal);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in files.Where(file => !covered.Contains(file.SitePath)).OrderBy(static file => file.SitePath, StringComparer.Ordinal))
            Append(digest, file.SitePath, file.SourcePath);
        foreach (var program in programs.OrderBy(static program => program.Module.SitePath, StringComparer.Ordinal))
            foreach (var library in program.Module.NativeLibraries ?? [])
                Append(digest, program.Module.SitePath, library);
        return Convert.ToHexStringLower(digest.GetHashAndReset());
    }

    private static IEnumerable<string> Covered(string module)
    {
        var folder = module[..(module.LastIndexOf('/') + 1)];
        return ModuleSuffixes.Select(suffix => module + suffix).Concat(SiteFiles.Select(name => folder + name));
    }

    // The path's length keeps it apart from what follows.
    private static void Append(IncrementalHash digest, string path, string source)
    {
        var name = Encoding.UTF8.GetBytes(path);
        digest.AppendData(BitConverter.GetBytes(name.Length));
        digest.AppendData(name);
        using var content = File.OpenRead(source);
        digest.AppendData(SHA256.HashData(content));
    }
}
