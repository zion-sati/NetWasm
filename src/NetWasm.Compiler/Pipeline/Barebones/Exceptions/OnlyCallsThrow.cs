// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// A failed check of a barebones program stops it, and so does a static constructor that throws. An exception comes from a throw, or
// out of a call.
internal sealed class OnlyCallsThrow : INonThrowingInstructionClassifier
{
    public bool Classify(CilOperation operation) => operation is not (CilOperation.Throw or CilOperation.Rethrow or
        CilOperation.Call or CilOperation.CallVirtual or CilOperation.CallIndirect or CilOperation.NewObject);
}
