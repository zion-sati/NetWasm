// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;

namespace NetWasm.Toolchain.Resolution;

internal sealed class JavaScriptClosureIntegrityVerifier(
    IJavaScriptClosureManifestReader manifests,
    IPhysicalContainmentChecker containment,
    IJavaScriptClosureEntryVerifier entries,
    IJavaScriptClosureFileLister files) : IJavaScriptClosureIntegrityVerifier
{
    private readonly IJavaScriptClosureManifestReader _manifests =
        manifests ?? throw new ArgumentNullException(nameof(manifests));
    private readonly IPhysicalContainmentChecker _containment =
        containment ?? throw new ArgumentNullException(nameof(containment));
    private readonly IJavaScriptClosureEntryVerifier _entries =
        entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IJavaScriptClosureFileLister _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Verify(
        string packageRoot,
        string manifestRelativePath,
        bool allowBundleCommand,
        bool allowJcoPatchProvenance)
    {
        if (!Path.IsPathFullyQualified(packageRoot))
        {
            throw new ArgumentException(
                "The package root must be an absolute path.",
                nameof(packageRoot));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(manifestRelativePath);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(packageRoot));
        var manifestPath = JavaScriptClosurePaths.ResolveContained(root, manifestRelativePath);
        var manifest = _manifests.Read(manifestPath);
        var closureRoot = Path.GetDirectoryName(manifestPath)!;
        _containment.Check(root, manifestPath);
        var paths = _entries.Verify(closureRoot, manifest.Files);
        var actualPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in _files.List(closureRoot))
        {
            if (string.Equals(
                    Path.GetFullPath(path),
                    Path.GetFullPath(manifestPath),
                    StringComparison.Ordinal))
            {
                continue;
            }

            var relativePath = JavaScriptClosurePaths.Normalize(Path.GetRelativePath(closureRoot, path));
            if (IsControlFile(
                    relativePath,
                    allowBundleCommand,
                    allowJcoPatchProvenance))
            {
                continue;
            }

            actualPaths.Add(relativePath);
        }

        if (!paths.SetEquals(actualPaths))
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest does not describe the exact closure inventory.");
        }
    }

    private static bool IsControlFile(
        string relativePath,
        bool allowBundleCommand,
        bool allowJcoPatchProvenance)
    {
        return string.Equals(relativePath, "package-lock.json", StringComparison.Ordinal)
            || string.Equals(relativePath, "notices.json", StringComparison.Ordinal)
            || string.Equals(relativePath, "closure-pack-items.props", StringComparison.Ordinal)
            || string.Equals(relativePath, "closure-policy.json", StringComparison.Ordinal)
            || (allowJcoPatchProvenance
                && string.Equals(
                    relativePath,
                    "patch-provenance.json",
                    StringComparison.Ordinal))
            || (allowBundleCommand
                && string.Equals(
                    relativePath,
                    "netwasm-bundle.mjs",
                    StringComparison.Ordinal));
    }
}
