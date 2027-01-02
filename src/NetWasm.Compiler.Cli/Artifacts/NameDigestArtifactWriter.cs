// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.Artifacts;

/// <summary>Takes the digests of an edit's names while the files are written, and leaves them beside the core module.</summary>
internal sealed class NameDigestArtifactWriter(
    ICompilerArtifactWriter artifacts, ICompilerSymbolSidecarSelector symbols, ITextFileWriter textFiles) : ICompilerArtifactWriter
{
    private readonly ICompilerArtifactWriter _artifacts = artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly ICompilerSymbolSidecarSelector _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITextFileWriter _textFiles = textFiles ?? throw new ArgumentNullException(nameof(textFiles));

    public void Write(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.NameDigestsPath is not { } path)
        {
            _artifacts.Write(request);
            return;
        }
        // The arrays that go to the files, and nobody changes them.
        var (type, method) = _symbols.Select(request);
        var types = Task.Run(() => Digest(type));
        var methods = Task.Run(() => Digest(method));
        _artifacts.Write(request);
        _textFiles.Write(path, JsonSerializer.Serialize(new(types.GetAwaiter().GetResult(), methods.GetAwaiter().GetResult()), LoadedCompilerJsonContext.Default.NameDigests));
    }

    private static NameDigest? Digest(CompilerSymbolSidecar? sidecar) =>
        sidecar is { Artifact.Bytes: var bytes } ? new(bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes))) : null;
}
