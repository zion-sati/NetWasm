// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

internal sealed class PromotableLocalFinder : IPromotableLocalFinder
{
    public Dictionary<int, CliTypeIdentity> Find(StructuredMethod method)
    {
        var locals = method.Header.LocalSignatureTypes;
        return method.Header.Instructions
            .Where(instruction =>
                method.InstructionEntryStacks.ContainsKey(instruction.Offset) &&
                instruction.Operation == CilOperation.LoadLocalAddress)
            .Select(CilOperandReader.GetIndex)
            .Where(index => (uint)index < (uint)locals.Length && IsPromotable(locals[index].StackKind))
            .Distinct()
            .ToDictionary(index => index, index => locals[index]);
    }

    private static bool IsPromotable(CliValueKind kind) => kind is
        CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or
        CliValueKind.F8 or CliValueKind.NativeInt;
}
