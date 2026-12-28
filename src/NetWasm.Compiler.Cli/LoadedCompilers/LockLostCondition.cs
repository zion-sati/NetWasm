// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

/// <summary>Holds if the lock's file was deleted: a build may have the next one, and then the project's files.</summary>
internal sealed class LockLostCondition(IFileLock taken) : IEndingCondition
{
    private readonly IFileLock _taken = taken ?? throw new ArgumentNullException(nameof(taken));

    public string? Reason => null;

    public bool Holds() => !_taken.Holds();
}
