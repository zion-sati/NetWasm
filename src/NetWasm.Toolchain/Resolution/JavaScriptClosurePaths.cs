// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;
using System.Text;

namespace NetWasm.Toolchain.Resolution;

// The paths a closure manifest may hold: relative, '/' separated, and usable on every platform.
internal static class JavaScriptClosurePaths
{
    public static string ResolveContained(string root, string relativePath)
    {
        if (Path.IsPathFullyQualified(relativePath))
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest contains an absolute path.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var relativeToRoot = Path.GetRelativePath(root, fullPath);
        if (string.Equals(relativeToRoot, ".", StringComparison.Ordinal)
            || string.Equals(relativeToRoot, "..", StringComparison.Ordinal)
            || relativeToRoot.StartsWith($"..{Path.DirectorySeparatorChar}",
                StringComparison.Ordinal)
            || relativeToRoot.StartsWith($"..{Path.AltDirectorySeparatorChar}",
                StringComparison.Ordinal)
            || Path.IsPathFullyQualified(relativeToRoot))
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest contains an unsafe path.");
        }

        return fullPath;
    }

    public static string Normalize(string path)
    {
        var normalized = path.Replace('\\', '/').Replace(Path.DirectorySeparatorChar, '/');
        var parts = normalized.Split('/');
        if (parts.Any(part => string.IsNullOrEmpty(part) || part is "." or ".."))
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest contains an unsafe path.");
        }

        foreach (var part in parts)
        {
            if (part.Any(character => character < 32
                    || character == 127
                    || "<>:\"|?*".Contains(character))
                || part.Contains(';')
                || part.Contains("$(", StringComparison.Ordinal)
                || part.Contains("@(", StringComparison.Ordinal)
                || part.Contains("%(", StringComparison.Ordinal)
                || part.EndsWith('.')
                || part.EndsWith(' '))
            {
                throw new InvalidDataException(
                    "The JavaScript closure integrity manifest contains a non-portable path.");
            }

            var stem = part.Split('.', 2)[0];
            if (stem.Equals("con", StringComparison.OrdinalIgnoreCase)
                || stem.Equals("prn", StringComparison.OrdinalIgnoreCase)
                || stem.Equals("aux", StringComparison.OrdinalIgnoreCase)
                || stem.Equals("nul", StringComparison.OrdinalIgnoreCase)
                || (stem.Length == 4
                    && (stem.StartsWith("com", StringComparison.OrdinalIgnoreCase)
                        || stem.StartsWith("lpt", StringComparison.OrdinalIgnoreCase))
                    && char.IsDigit(stem[3])))
            {
                throw new InvalidDataException(
                    "The JavaScript closure integrity manifest contains a reserved path.");
            }
        }

        return normalized;
    }

    public static string PortableKey(string path)
    {
        // Windows and the default macOS volume comparison are case-insensitive;
        // Unicode normalization also prevents an NFC/NFD pair from becoming two
        // files in a Linux-built package that cannot be extracted portably.
        return path.Normalize(NormalizationForm.FormKC).ToUpperInvariant();
    }
}
