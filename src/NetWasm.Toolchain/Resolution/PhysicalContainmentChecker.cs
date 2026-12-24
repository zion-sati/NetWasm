// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.Toolchain.Resolution;

internal sealed class PhysicalContainmentChecker : IPhysicalContainmentChecker
{
    public void Check(string root, string candidate)
    {
        var physicalRoot = ResolvePhysicalPath(root);
        var physicalCandidate = ResolvePhysicalPath(candidate);
        var relative = Path.GetRelativePath(physicalRoot, physicalCandidate);
        if (string.Equals(relative, ".", StringComparison.Ordinal)
            || string.Equals(relative, "..", StringComparison.Ordinal)
            || relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal)
            || Path.IsPathFullyQualified(relative))
        {
            throw new InvalidDataException(
                "The JavaScript closure path resolves outside its package root.");
        }
    }

    private static string ResolvePhysicalPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        var remainder = fullPath[root.Length..];
        var parts = remainder.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            FileSystemInfo link = Directory.Exists(current)
                ? new DirectoryInfo(current)
                : new FileInfo(current);
            var target = link.Exists
                ? link.ResolveLinkTarget(returnFinalTarget: true)
                : null;
            if (target is not null)
            {
                current = target.FullName;
            }
        }

        return Path.GetFullPath(current);
    }
}
