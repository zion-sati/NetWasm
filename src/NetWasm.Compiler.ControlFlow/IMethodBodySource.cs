// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>Where a method's body comes from: this compile's analysis, or what the last compile kept of it.</summary>
internal interface IMethodBodySource
{
    ValidatedControlFlowGraph ControlFlow { get; }

    MethodBodyFacts Facts { get; }

    // The CIL the analysis left the method with. Reading a kept one analyzes nothing, and it lacks the proofs.
    CilMethodBody Settled { get; }

    // Whether this compile read and analyzed the body.
    bool WasRead { get; }
}
