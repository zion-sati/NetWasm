// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Whether an instruction may publish its roots (a newobj, those of its allocation) on a rare branch alone: before the
// call of the one target that may collect, where an inline allocation (a string's too) falls back to the collector, or where a static
// field's type still has to run its initializer, the only reason why such an access is a safepoint. After it a slot is
// known only as far as it was before. In a protected block or a filter the emitters publish where the instruction
// stands, which this rule may still call rare: it only knows less then.
internal static class RarePublication
{
    public static bool Is(CilInstruction instruction, SafepointRootMap point, MethodEmissionContext context) =>
        !point.IdleTargets.IsEmpty ||
        instruction.Operation is CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField ||
        context.ConditionalAllocationRoots && instruction.Operation == CilOperation.NewObject ||
        context.StringAllocations.Contains(instruction.Offset);
}
