// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Artifacts;

internal sealed class PlacedSymbolChecker : IPlacedSymbolChecker
{
    public bool Check(string path, SymbolSidecarArtifact artifact)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(artifact);
        if (artifact.Bytes.Length < SymbolSidecarWriter.HeaderSize) return false;
        Span<byte> header = stackalloc byte[SymbolSidecarWriter.HeaderSize];
        try
        {
            using var file = File.OpenRead(path);
            return file.Length == artifact.Bytes.Length && file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length &&
                header.SequenceEqual(artifact.Bytes.AsSpan(0, header.Length));
        }
        // Then the edit writes it.
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
