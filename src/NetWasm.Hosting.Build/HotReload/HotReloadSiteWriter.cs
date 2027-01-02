// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>
/// Puts hot reload's page side into a site: the module, in every page and in what starts a program, the programs' patches,
/// and the record of the build, which the caller places once the rest is where the site is served from.
/// </summary>
internal sealed class HotReloadSiteWriter : IHotReloadSiteWriter
{
    // What the module has in place of the site's digest.
    private const string DigestMark = "NETWASM_SITE_DIGEST";

    private readonly IHotReloadProgramReader _programs;
    private readonly ISiteDigestCalculator _digests;
    private readonly IReadOnlyList<ISiteFileRewriter> _rewriters;
    private readonly IHotReloadRecordFormatter _records;
    private readonly IChangedFileWriter _files;

    public HotReloadSiteWriter(IHotReloadProgramReader programs, ISiteDigestCalculator digests,
        IReadOnlyList<ISiteFileRewriter> rewriters, IHotReloadRecordFormatter records, IChangedFileWriter files)
    {
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
        _digests = digests ?? throw new ArgumentNullException(nameof(digests));
        _rewriters = rewriters ?? throw new ArgumentNullException(nameof(rewriters));
        _records = records ?? throw new ArgumentNullException(nameof(records));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    public HotReloadSite Write(HotReloadSiteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var programs = _programs.Read(request.Files);
        var digest = _digests.Calculate(request.Files, programs);
        var replaced = Rewrite(request);
        var module = Path.Combine(request.OutputDirectory, "netwasm.hot-reload.mjs");
        _files.Write(module, Encoding.UTF8.GetBytes(File.ReadAllText(request.ModuleSourcePath).Replace(DigestMark, digest, StringComparison.Ordinal)));
        var record = Path.Combine(request.OutputDirectory, "next", "netwasm.hot-reload.json");
        _files.Write(record, Encoding.UTF8.GetBytes(_records.Format(digest, request.ModuleSitePath, programs)));
        return new(replaced,
            [new(module, request.ModuleSitePath), .. programs.SelectMany(Patches)],
            new(record, Path.ChangeExtension(request.ModuleSitePath, ".json")));
    }

    private static IEnumerable<HotReloadSiteFile> Patches(HotReloadProgram program)
    {
        if (program.PatchPath is { } patch) yield return new(patch, HotReloadPaths.Patch(program));
        if (program.LoadPatchPath is { } load) yield return new(load, HotReloadPaths.LoadPatch(program));
    }

    private Dictionary<int, string> Rewrite(HotReloadSiteRequest request)
    {
        var replaced = new Dictionary<int, string>();
        for (var index = 0; index < request.Files.Count; index++)
        {
            var file = request.Files[index];
            if (_rewriters.Select(rewriter => rewriter.Rewrite(file, request.ModuleSitePath)).FirstOrDefault(static text => text is not null) is not { } content)
                continue;
            // A site can have files outside its own folder.
            var path = Path.Combine([request.OutputDirectory, "files", .. file.SitePath.Split('/', ':').Select(static part => part == ".." ? "__" : part)]);
            _files.Write(path, Encoding.Latin1.GetBytes(content));
            replaced.Add(index, path);
        }
        return replaced;
    }
}
