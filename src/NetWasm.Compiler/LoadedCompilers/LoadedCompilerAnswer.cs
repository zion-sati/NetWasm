// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.LoadedCompilers;

internal enum LoadedCompilerAnswerKind
{
    // The request is being worked on. It is the last word of one that ended without an answer.
    Accepted,
    // The files are written, and these are the lines to show.
    Compiled,
    // Nothing is written, and the asking nwc compiles.
    NotServed,
    // The loaded compiler ends: it was asked to, or it is not the one this build would run. The lines say which.
    Ending,
    // What the asking nwc makes of Compiled where the edit is not kept. No loaded compiler says it.
    Dropped,
    // What the asking nwc makes of Accepted where another build took the project over. No loaded compiler says it.
    Replaced,
}

internal sealed record LoadedCompilerAnswer(LoadedCompilerAnswerKind Kind)
{
    // The most bytes one has: its lines are those of a compile.
    public const int Longest = 16 * 1024 * 1024;

    public ImmutableArray<string> Lines { get; init; } = [];
}
