// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.FastEdits.Placing;

internal sealed class EditPlacementPlanner(
    IHotReloadProgramReader programs,
    IHotReloadRecordUpdater records,
    IStartupFileUpdater startups,
    INameDigestReader names) : IEditPlacementPlanner
{
    private static readonly ImmutableArray<string> Suffixes = [".patch.wasm", ".load.wasm", ".hot-reload.json"];

    private readonly IHotReloadProgramReader _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly IHotReloadRecordUpdater _records = records ?? throw new ArgumentNullException(nameof(records));
    private readonly IStartupFileUpdater _startups = startups ?? throw new ArgumentNullException(nameof(startups));
    private readonly INameDigestReader _names = names ?? throw new ArgumentNullException(nameof(names));

    public EditPlacement Plan(string folder, EditSite site)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        ArgumentNullException.ThrowIfNull(site);
        // A build makes JavaScript of them.
        if (!IsSame(Of(folder, site.InteropManifest), site.InteropManifest) || !IsSame(Of(folder, site.CompilerMetadata), site.CompilerMetadata))
            throw new BuildNeededException("the edit changes what the program takes from its host or gives to it");
        var types = Placed(site.TypeSymbols);
        var methods = Placed(site.MethodSymbols);
        var names = _names.Read(Of(folder, site.CoreModule), types, methods);
        var moved = new List<MovedFile>();
        var digests = ImmutableDictionary.CreateBuilder<string, string>();
        Move("type-names", types, site.TypeSymbols, names.Types);
        Move("stack-trace-names", methods, site.MethodSymbols, names.Methods);
        // A page reads the names before it takes a patch, so the record comes last.
        return new([.. moved], [
            new(site.Startup, Encoding.UTF8.GetBytes(_startups.Update(File.ReadAllText(site.Startup), digests.ToImmutable()))),
            .. Patches(folder, site)]);

        string? Placed(string? path) => path is null ? null : Of(folder, path);

        void Move(string kind, string? from, string? to, string? digest)
        {
            if (from is null || to is null || digest is null) return;
            digests.Add(kind, digest);
            moved.Add(new(from, to));
        }
    }

    private IEnumerable<WrittenFile> Patches(string folder, EditSite site)
    {
        var next = Program(Of(folder, site.CoreModule), site);
        var last = Program(site.Module, site);
        if (next.Build.Module != last.Build.Module) throw new BuildNeededException("the edit needs the whole module");
        // Only names or lines changed.
        if (next.Build.Build == last.Build.Build) return [];
        if (next.LoadPatchPath is null || next.PatchPath is null && next.Build.Restart is null) throw new BuildNeededException("nwc made no patch of the edit");
        var record = _records.Update(File.ReadAllText(site.Record), site.RecordSitePath, next) ??
            throw new BuildNeededException($"the last build's record does not have {next.Build.Program}");
        return [.. Beside(site.CoreModule), .. Beside(site.Module), new(site.Record, Encoding.UTF8.GetBytes(record))];

        // The next build finds what the one before would have left.
        IEnumerable<WrittenFile> Beside(string module) => Suffixes.Select(suffix =>
        {
            var from = Of(folder, site.CoreModule) + suffix;
            return new WrittenFile(module + suffix, File.Exists(from) ? File.ReadAllBytes(from) : null);
        });
    }

    private HotReloadProgram Program(string module, EditSite site) =>
        _programs.Read([new(module, site.ModuleSitePath)]) is [var program] ? program : throw new BuildNeededException($"{module} has no record of its build");

    private static string Of(string folder, string path) => Path.Combine(folder, Path.GetFileName(path));

    private static bool IsSame(string one, string other) => File.ReadAllBytes(one).AsSpan().SequenceEqual(File.ReadAllBytes(other));
}
