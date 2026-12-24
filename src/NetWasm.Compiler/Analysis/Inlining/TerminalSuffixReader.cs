// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class TerminalSuffixReader : ITerminalSuffixReader
{
    public ImmutableArray<CilInstruction>? Read(TerminalContinuationInliningRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = request.CallerBody;
        var suffix = body.Instructions[(request.CallIndex + 1)..];
        if (suffix.IsEmpty ||
            suffix[^1].Operation != CilOperation.Return ||
            suffix[..^1].Any(static instruction =>
                IsUnsupportedSuffixOperation(instruction.Operation)) ||
            !HasValidCallerReturnStack(
                body,
                suffix[^1],
                request.InstructionEntryStacks))
        {
            return null;
        }

        return suffix;
    }

    private static bool HasValidCallerReturnStack(
        CilMethodBody body,
        CilInstruction instruction,
        IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> entryStacks)
    {
        if (!entryStacks.TryGetValue(instruction.Offset, out var stack))
        {
            return false;
        }

        var returnType = (body.MethodInstance?.Signature ?? body.Method.Signature)
            .ReturnType;
        return returnType == CliValueKind.Void
            ? stack.IsEmpty
            : stack is [var value] && value == returnType;
    }

    private static bool IsUnsupportedSuffixOperation(CilOperation operation) =>
        operation is
            CilOperation.Branch or
            CilOperation.BranchIfTrue or
            CilOperation.BranchIfFalse or
            CilOperation.BranchIfEqual or
            CilOperation.BranchIfNotEqual or
            CilOperation.BranchIfGreaterThanSigned or
            CilOperation.BranchIfGreaterThanUnsigned or
            CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfLessThanUnsigned or
            CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned or
            CilOperation.Throw or
            CilOperation.Rethrow or
            CilOperation.Leave or
            CilOperation.EndFinally or
            CilOperation.EndFilter or
            CilOperation.Return or
            CilOperation.LocalAllocate or
            CilOperation.Constrained or
            CilOperation.Volatile or
            CilOperation.Readonly or
            CilOperation.Unaligned or
            CilOperation.Break;
}
