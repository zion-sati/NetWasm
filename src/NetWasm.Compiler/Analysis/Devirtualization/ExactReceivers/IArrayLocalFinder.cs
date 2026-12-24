// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IArrayLocalFinder
{
    // The locals of another declared type that every store gives a value of one SZ array type.
    IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body, StackSlotProducers producers);
}
