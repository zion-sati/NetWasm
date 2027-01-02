// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

internal sealed class DeclineCallInserter(IRuntimeAsyncMethodFinder decline) : IDeclineCallInserter
{
    private readonly IRuntimeAsyncMethodFinder _decline = decline ?? throw new ArgumentNullException(nameof(decline));

    public CilMethodBody Insert(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return RenumberedInstructions.Splice(body,
            [.. body.Instructions.Select(instruction => new List<CilInstruction> { instruction })],
            [new CilInstruction(0, 1, CilOperation.Call, new CilOperand.MethodInstance(_decline.Find()))]);
    }
}
