// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.ReusedLocals;

// Every newobj makes an object that can be replaced.
internal sealed class NewObjects : IReplaceableConstructionReader
{
    public ReplaceableConstruction? Read(CilInstruction instruction) => instruction.Operation == CilOperation.NewObject
        ? new(ObjectReplacementFixtures.Pair, ((CilOperand.MethodInstance)instruction.Operand).Value, [])
        : null;
}
