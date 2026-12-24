// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class CallMover(IWindowCopier windows) : ICallMover
{
    private readonly IWindowCopier _windows = windows ?? throw new ArgumentNullException(nameof(windows));

    public void Move(CallHoistingState state, int jump, ImmutableArray<MovableCall> moved)
    {
        List<CilInstruction>? prefix = null;
        foreach (var (first, call, target) in moved)
        {
            var replacements = state.Replacements;
            prefix ??= [];
            var type = CliTypeIdentity.Primitive(target.Signature.ReturnType == CliValueKind.F4 ? "f4" : "f8",
                target.Signature.ReturnType);
            state.Locals.Add(type.StackKind);
            state.LocalTypes.Add(type);
            var local = state.Locals.Count - 1;
            _windows.Copy(state, first, call, prefix);
            state.Hoisted[call] = first;
            prefix.Add(new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(local)));
            // The first instruction keeps its offset, so a jump to it still lands.
            replacements[first] = [new CilInstruction(0, 1, CilOperation.LoadLocal, new CilOperand.Index(local))];
        }
        if (prefix is not null)
        {
            state.Replacements[jump] = [.. prefix, state.Instructions[jump]];
        }
    }
}
