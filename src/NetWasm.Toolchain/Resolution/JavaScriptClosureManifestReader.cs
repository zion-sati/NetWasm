// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Text.Json;
using NetWasm.Toolchain.Manifest;

namespace NetWasm.Toolchain.Resolution;

internal sealed class JavaScriptClosureManifestReader : IJavaScriptClosureManifestReader
{
    private static readonly ToolchainJsonContext Json = new(new()
    {
        PropertyNameCaseInsensitive = true,
    });

    public JcoClosureIntegrityManifest Read(string path)
    {
        if (!File.Exists(path))
        {
            throw new ToolchainAssetMissingException(path);
        }

        JcoClosureIntegrityManifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(
                File.ReadAllText(path),
                Json.JcoClosureIntegrityManifest)
                ?? throw new InvalidDataException(
                    "The JavaScript closure integrity manifest is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest is invalid.",
                exception);
        }

        if (!string.Equals(manifest.SchemaVersion, "1", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest schema is unsupported.");
        }

        if (manifest.Files.IsDefaultOrEmpty)
        {
            throw new InvalidDataException(
                "The JavaScript closure integrity manifest contains no files.");
        }

        return manifest;
    }
}
