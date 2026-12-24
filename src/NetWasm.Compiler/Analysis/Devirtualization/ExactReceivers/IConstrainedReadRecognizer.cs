// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IConstrainedReadRecognizer
{
    // Whether the local's address loaded at `address` only serves as the receiver of a constrained call.
    bool IsRead(ImmutableArray<CilInstruction> instructions, StackSlotProducers producers, int address);
}
