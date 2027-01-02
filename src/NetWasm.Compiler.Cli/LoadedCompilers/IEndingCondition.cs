// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal interface IEndingCondition
{
    // Whether the loaded compiler has to end.
    bool Holds();

    // Told by the next build once it holds. Null where the user ended it, or has another one.
    string? Reason { get; }
}
