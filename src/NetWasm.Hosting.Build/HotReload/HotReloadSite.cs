// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.HotReload;

/// <summary>A file of a site: its source, and the path it is served at.</summary>
/// <param name="SourcePath">The file on disk.</param>
/// <param name="SitePath">The path relative to the site's root, with forward slashes.</param>
/// <param name="StartsProgram">Whether it is a generated module that starts a program in a page or a worker.</param>
/// <param name="NativeLibraries">The native libraries linked into it, which its build ID does not cover.</param>
internal sealed record HotReloadSiteFile(
    string SourcePath, string SitePath, bool StartsProgram = false, IReadOnlyList<string>? NativeLibraries = null);

/// <summary>What the compiler wrote beside a program's module about its hot-reload build.</summary>
/// <param name="Module">The build the module is of. A program that starts from an earlier one than this needs the load patch.</param>
internal sealed record HotReloadBuild(string Program, string Build, string Module, string? From, string? Restart);

/// <summary>A program of the site, with the patch for one that runs and the patch for one that starts, where the build has them.</summary>
internal sealed record HotReloadProgram(HotReloadSiteFile Module, HotReloadBuild Build, string? PatchPath, string? LoadPatchPath);

/// <param name="Files">The site's files.</param>
/// <param name="ModuleSitePath">The path the page's hot reload module is served at.</param>
/// <param name="ModuleSourcePath">The module as the SDK has it, without the site's digest.</param>
/// <param name="OutputDirectory">Where the files of the build go.</param>
internal sealed record HotReloadSiteRequest(
    IReadOnlyList<HotReloadSiteFile> Files, string ModuleSitePath, string ModuleSourcePath, string OutputDirectory);

/// <param name="Replaced">The sources that replace those of the request's files, by index.</param>
/// <param name="Added">The files the site has besides, the record not among them.</param>
/// <param name="Record">The record of the newest build, which has to reach the site after every other file.</param>
internal sealed record HotReloadSite(
    IReadOnlyDictionary<int, string> Replaced, IReadOnlyList<HotReloadSiteFile> Added, HotReloadSiteFile Record);

internal interface IHotReloadProgramReader
{
    IReadOnlyList<HotReloadProgram> Read(IReadOnlyList<HotReloadSiteFile> files);
}

internal interface ISiteDigestCalculator
{
    // A digest of everything a running page would have to load again to see. An edit that its programs can take changes nothing of it.
    string Calculate(IReadOnlyList<HotReloadSiteFile> files, IReadOnlyList<HotReloadProgram> programs);
}

internal interface ISiteFileRewriter
{
    // The file's content with the hot reload module in it, or null when the file is not this rewriter's to change.
    string? Rewrite(HotReloadSiteFile file, string moduleSitePath);
}

internal interface IHotReloadRecordFormatter
{
    // What the page reads of the newest build.
    string Format(string siteDigest, string moduleSitePath, IReadOnlyList<HotReloadProgram> programs);
}

internal interface IHotReloadRecordUpdater
{
    // The record with another entry for this program and all else as it is: what a build of the same site writes, if only this
    // program has changed. Null if the record does not have the program.
    string? Update(string record, string moduleSitePath, HotReloadProgram program);
}

internal interface IChangedFileWriter
{
    // Writes the file in one step, unless it has this content already.
    void Write(string path, byte[] content);
}

internal interface IHotReloadSiteWriter
{
    HotReloadSite Write(HotReloadSiteRequest request);
}
