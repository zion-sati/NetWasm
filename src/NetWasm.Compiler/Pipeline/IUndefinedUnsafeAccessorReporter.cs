// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline;

// Reports the reached UnsafeAccessors whose shape .NET leaves undefined.
internal interface IUndefinedUnsafeAccessorReporter
{
    void Report(ReachableProgram program);
}
