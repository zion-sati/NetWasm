// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachineShapes;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class StateMachineAwaitRewriter(
    Func<IRuntimeAsyncMemberResolver> members,
    IAwaitSuspensionReader suspensions,
    IKnownAwaitableReader awaitables,
    IInstructionDropper dropper) : IStateMachineAwaitRewriter
{
    private readonly IInstructionDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));
    private readonly Func<IRuntimeAsyncMemberResolver> _members = members ?? throw new ArgumentNullException(nameof(members));
    private readonly IAwaitSuspensionReader _suspensions = suspensions ?? throw new ArgumentNullException(nameof(suspensions));
    private readonly IKnownAwaitableReader _awaitables = awaitables ?? throw new ArgumentNullException(nameof(awaitables));

    public bool Rewrite(
        CilMethodBody moveNext,
        int call,
        int stateLocal,
        IReadOnlyDictionary<int, int> positions,
        bool[] temporaries,
        MoveNextRewrite rewrite,
        bool fieldsStay)
    {
        ArgumentNullException.ThrowIfNull(moveNext);
        ArgumentNullException.ThrowIfNull(rewrite);
        var instructions = moveNext.Instructions;
        if (_suspensions.Read(instructions, call, stateLocal, positions) is not { } suspension) return false;
        var (start, awaiter, resumeEnd, getResult) = suspension;
        if (_awaitables.Read(instructions, suspension, temporaries, fieldsStay) is var (first, type))
        {
            // The awaitable's own Await, on to the GetResult, whose value is the Await's. A field's machine address
            // before GetResult stays for the field access to take.
            _dropper.Drop(rewrite, first + 1, resumeEnd - (first + 1));
            Array.Fill(rewrite.Blocked, true, resumeEnd, getResult - resumeEnd);
            _dropper.Drop(rewrite, getResult, 2);
            rewrite.Replaced[first] = [Call(_members().Resolve(new RuntimeAsyncMember.AsyncHelpersForAwaited("Await", type)))];
            return true;
        }

        // Any other awaiter: its own await after the IsCompleted test, then GetResult.
        _dropper.Drop(rewrite, start, resumeEnd - start);
        rewrite.Replaced[start] =
        [
            Op(CilOperation.LoadLocal, new CilOperand.Index(awaiter)),
            Call(_members().Resolve(new RuntimeAsyncMember.AsyncHelpersNamed(
                IsBuilderCall(instructions[call], "AwaitUnsafeOnCompleted") ? "UnsafeAwaitAwaiter" : "AwaitAwaiter",
                [moveNext.LocalSignatureTypes[awaiter]]))),
        ];
        return true;
    }
}
