// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace NetWasm.UpstreamTests;

/// <summary>
/// A suite's <c>upstream.json</c>: which dotnet/runtime test files it carries, from which commit, the few
/// replacements NetWasm needs in them, and the tests a platform skips.
/// </summary>
internal sealed record UpstreamManifest(
    string Repository,
    string Commit,
    IReadOnlyList<UpstreamSource> Sources,
    IReadOnlyList<UpstreamReplacement> Replacements,
    IReadOnlyList<UpstreamSkip> Skips,
    IReadOnlyList<UpstreamExpectedFailure>? ExpectedFailures = null)
{
    public const string FileName = "upstream.json";

    public static UpstreamManifest Read(string suiteDirectory)
    {
        string path = Path.Combine(suiteDirectory, FileName);
        UpstreamManifest? manifest = JsonSerializer.Deserialize(File.ReadAllText(path), UpstreamJsonContext.Default.UpstreamManifest);
        if (manifest is null || string.IsNullOrEmpty(manifest.Commit) || manifest.Sources is null)
        {
            throw new InvalidDataException($"{path} needs a commit and sources.");
        }

        return manifest with
        {
            Replacements = manifest.Replacements ?? [],
            Skips = manifest.Skips ?? [],
            ExpectedFailures = manifest.ExpectedFailures ?? [],
        };
    }

    public void Write(string suiteDirectory) =>
        File.WriteAllText(Path.Combine(suiteDirectory, FileName), JsonSerializer.Serialize(this, UpstreamJsonContext.Default.UpstreamManifest) + "\n");
}

/// <summary>Files copied from <see cref="From"/> (a directory of the runtime repository) into <c>upstream/</c><see cref="To"/>.</summary>
internal sealed record UpstreamSource(string From, string To, IReadOnlyList<string> Files);

/// <summary>An exact text replacement in one copied file, made after the copy; <see cref="Old"/> must occur once.</summary>
internal sealed record UpstreamReplacement(string File, string Old, string New, string Reason);

/// <summary>
/// A test method (<c>Class.Method</c>) that does not run on <see cref="Platform"/> (<c>netwasm</c>, <c>desktop</c> or
/// <c>all</c>).
/// </summary>
internal sealed record UpstreamSkip(string Test, string Platform, string Reason);

/// <summary>
/// Rows of a test method (<c>Class.Method</c>; every row when <see cref="Rows"/> is empty) that fail on <see cref="Platform"/>
/// for a known reason. They are reported as skipped while they fail, and fail the test once they pass, so the entry is
/// removed when the platform catches up.
/// </summary>
internal sealed record UpstreamExpectedFailure(string Test, string Platform, IReadOnlyList<int>? Rows, string Reason);
