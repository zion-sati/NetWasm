// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using NetWasm.Toolchain.Manifest;

namespace NetWasm.Toolchain.Resolution;

internal sealed class JavaScriptClosureEntryVerifier(IPhysicalContainmentChecker containment) : IJavaScriptClosureEntryVerifier
{
    private readonly IPhysicalContainmentChecker _containment =
        containment ?? throw new ArgumentNullException(nameof(containment));

    public IReadOnlySet<string> Verify(string closureRoot, ImmutableArray<JcoClosureIntegrityEntry> entries)
    {
        var paths = new HashSet<string>(StringComparer.Ordinal);
        var portablePaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Path);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Sha256);
            var relativePath = JavaScriptClosurePaths.Normalize(entry.Path);
            if (!string.Equals(relativePath, entry.Path, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "The JavaScript closure integrity manifest must use '/' path separators.");
            }
            if (!paths.Add(relativePath))
            {
                throw new InvalidDataException(
                    $"The JavaScript closure integrity manifest contains duplicate path '{relativePath}'.");
            }

            if (!portablePaths.Add(JavaScriptClosurePaths.PortableKey(relativePath)))
            {
                throw new InvalidDataException(
                    $"The JavaScript closure integrity manifest contains a case or Unicode alias for '{relativePath}'.");
            }

            var assetPath = JavaScriptClosurePaths.ResolveContained(closureRoot, relativePath);
            _containment.Check(closureRoot, assetPath);
            if (!IsRegularFile(assetPath))
            {
                throw new ToolchainAssetMissingException(assetPath);
            }

            var actualSha256 = Convert.ToHexString(
                SHA256.HashData(File.ReadAllBytes(assetPath)));
            if (!string.Equals(actualSha256, entry.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"SHA-256 digest mismatch for '{assetPath}'.");
            }
        }

        return paths;
    }

    private static bool IsRegularFile(string path)
    {
        return File.Exists(path)
            && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
    }
}
