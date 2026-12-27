// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.LoadedCompilers;

internal enum LoadedCompilerRequestKind
{
    Compile,
    End,
    // After an answer that an edit is compiled, on the same connection: the page gets it, and the next edit follows it.
    Keep,
    // The page does not get it. A client that is gone says the same.
    Drop,
}

/// <summary>What a build may ask: the compile the loaded compiler was started for, over the files as they are now, or that it ends.</summary>
internal sealed record LoadedCompilerRequest(int Protocol, LoadedCompilerRequestKind Kind)
{
    // Changes with what a request or an answer means.
    public const int CurrentProtocol = 1;

    // The most bytes one has.
    public const int Longest = 4096;

    public LoadedCompilerVersions? Versions { get; init; }

    // Whether the module is needed whole, and not a patch for the one the last build left.
    public bool WholeModule { get; init; }

    // The name of the edit's folder, for one that no build has made. The folder it is in is the command line's.
    public string? Edit { get; init; }
}

/// <summary>Digests of what a loaded compiler was started with: one that differs is not the compiler this build would run.</summary>
internal sealed record LoadedCompilerVersions(string Compiler, string CommandLine, string Environment);
