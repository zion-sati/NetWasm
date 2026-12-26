// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Whether a method keeps the address it takes. One the compiler answers for itself and one without a body to read do;
// another does what the methods it passes the address on to do.
internal sealed class KeptArgumentReader(
    ICalleeMethodBodyReader bodies,
    IRuntimeIntrinsicRegistry intrinsics,
    IStructFieldUseReader uses,
    IArgumentTypeReader argumentTypes) : IOwnAnswerReader<PassedAddress>
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IStructFieldUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public ImmutableArray<PassedAddress>? Read(PassedAddress question)
    {
        var (callee, argument) = question;
        if (_intrinsics.TryGetIntrinsic(callee.Definition.Key, out _) || !callee.Definition.HasManagedBody ||
            _argumentTypes.Read(callee, argument)?.Unmodified() is not { StackKind: CliValueKind.ManagedAddress, ElementType: { } addressed } ||
            !_bodies.TryReadMethodBody(callee, out var body) || Replaces(body, argument))
        {
            return null;
        }
        var uses = _uses.Read(body, CilOperation.LoadArgument, new Dictionary<int, CliTypeIdentity> { [argument] = addressed });
        return uses.Any(static use => use.Kind == StructFieldUseKind.Kept)
            ? null
            : [.. uses.Where(static use => use.Kind == StructFieldUseKind.Passed).Select(static use => new PassedAddress(use.Callee!, use.Argument))];
    }

    // Whether the argument may hold another address than the one passed, or give the one passed to a reader not followed.
    private static bool Replaces(CilMethodBody body, int argument) => body.Instructions.Any(instruction => instruction is
    {
        Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
        Operand: CilOperand.Index { Value: var stored },
    } && stored == argument);
}
