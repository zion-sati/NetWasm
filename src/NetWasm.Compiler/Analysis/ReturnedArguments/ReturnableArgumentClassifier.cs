// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// Asked for each call of the callee, so the answer is kept.
internal sealed class ReturnableArgumentClassifier(ICalleeMethodBodyReader bodies, IPassedAddressLifetimeReader lifetimes) : IReturnableArgumentClassifier
{
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IPassedAddressLifetimeReader _lifetimes = lifetimes ?? throw new ArgumentNullException(nameof(lifetimes));
    private readonly ConcurrentDictionary<(string Callee, int Argument), bool> _answers = new();

    public bool CanReturn(MethodInstanceModel callee, int argument)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return _answers.GetOrAdd((callee.CanonicalName, argument), _ => !Replaces(callee, argument) && !_lifetimes.Outlives(callee, argument));
    }

    // Whether the argument may come to refer to something else, or its own address is taken.
    private bool Replaces(MethodInstanceModel callee, int argument) =>
        !_bodies.TryReadMethodBody(callee, out var body) || body.Instructions.Any(instruction => instruction is
        {
            Operation: CilOperation.StoreArgument or CilOperation.LoadArgumentAddress,
            Operand: CilOperand.Index { Value: var index },
        } && index == argument);
}
