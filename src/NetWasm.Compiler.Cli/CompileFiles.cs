// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;

namespace NetWasm.Compiler.Cli;

/// <summary>The files of one compile: where it reads the program's own assembly, and where it writes what its options ask for.</summary>
internal sealed record CompileFiles(string Assembly, string Module, string CallbackObject)
{
    public string? RuntimeLayout { get; init; }
    public string? InteropManifest { get; init; }
    public string? CompilerMetadata { get; init; }
    public string? TypeSymbols { get; init; }
    public string? MethodSymbols { get; init; }

    // Only an edit has it: whoever places the names of a build takes their digests then.
    public string? NameDigests { get; init; }

    // Only an edit has them too. A build writes its names where they are.
    public SymbolFilesInPlace? SymbolsInPlace { get; init; }
}
