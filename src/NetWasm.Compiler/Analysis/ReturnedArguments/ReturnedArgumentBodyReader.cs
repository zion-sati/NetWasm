// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// The body of a returned-argument copy is the method's with the argument itself where the method has a reference to it: its
// address is as good a reference as the caller's, since nothing holds it once the method has returned. Each ret then returns the
// arguments' values after the method's result.
internal sealed class ReturnedArgumentBodyReader(IMethodBodyReader bodies, IReturnedValueMembersResolver members, IReplacedInstructionSplicer splicer)
    : IMethodBodyReader
{
    private readonly IMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IReturnedValueMembersResolver _members = members ?? throw new ArgumentNullException(nameof(members));
    private readonly IReplacedInstructionSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => _bodies.ReadMethodBody(method);

    public CilMethodBody ReadMethodBody(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.ReturnedArguments is not { } returned) return _bodies.ReadMethodBody(method);
        var body = _bodies.ReadMethodBody(method.WithoutKnownArguments());
        ImmutableArray<(CilOperation, CilOperand)> ending =
        [
            .. returned.Arguments.Select(static argument => (CilOperation.LoadArgument, (CilOperand)new CilOperand.Index(argument))),
            .. returned.Values.Length == 1
                ? ImmutableArray<(CilOperation, CilOperand)>.Empty
                : [(CilOperation.NewObject, new CilOperand.MethodInstance(_members.Resolve(returned.Values).Constructor))],
            (CilOperation.Return, new CilOperand.None()),
        ];
        var replaced = new Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            if (instruction.Operation == CilOperation.Return)
            {
                replaced[index] = ending;
            }
            else if (instruction is { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } && returned.Arguments.Contains(argument))
            {
                replaced[index] = [(CilOperation.LoadArgumentAddress, instruction.Operand)];
            }
        }
        return _splicer.Splice(body, replaced) with { MaxStack = body.MaxStack + returned.Arguments.Length, MethodInstance = method };
    }
}
