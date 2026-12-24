// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExitMatcher
{
    // The source instruction a block's exit stands for, or null for an exit that is no instruction; fails when the exit
    // does not match the source.
    CilInstruction? Match(StructuredBlockExit exit, StructuredMethod method, StructuredSourceIndex index);
}
