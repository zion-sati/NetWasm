// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Splitting;

// A value the analysis cannot know keeps the code after the lambda's call running, as it does once the piece loads: a
// body that only throws would leave that code never reached.
internal sealed class LazyPieceBodyStubber : ILazyPieceBodyStubber
{
    public CilMethodBody Stub(CilMethodBody body, MethodInstanceModel lambda, MethodInstanceModel unknown)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(lambda);
        ArgumentNullException.ThrowIfNull(unknown);
        var call = new CilInstruction(0, 5, CilOperation.Call, new CilOperand.MethodInstance(unknown));
        ImmutableArray<CilInstruction> instructions = lambda.Signature.ReturnType == CliValueKind.Void
            ?
            [
                call,
                new(5, 6, CilOperation.Pop, new CilOperand.None()),
                new(6, 7, CilOperation.Return, new CilOperand.None()),
            ]
            :
            [
                call,
                new(5, 10, CilOperation.UnboxAny, new CilOperand.TypeIdentity(lambda.Signature.ReturnSignatureType)),
                new(10, 11, CilOperation.Return, new CilOperand.None()),
            ];
        return body with
        {
            MaxStack = 1,
            Locals = [],
            LocalSignatureTypes = [],
            Instructions = instructions,
            ExceptionRegions = [],
            PinnedLocals = [],
            ArrayBoundsProof = null,
            IntegerCheckProof = null,
            ArrayStoreProof = null,
            MissingMember = null,
        };
    }
}
