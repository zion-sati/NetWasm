// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// A variable a method lends to a call by its address must be in memory while the call runs, and so in every other use. A copy of
// the callee that takes the value and returns it leaves the variable a plain one (ReturnedArgumentBodyReader).
internal sealed class ReturnedArgumentCallRewriter(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IStackValueOriginAnalysis origins,
    IReturnedArgumentCallFinder calls,
    IReturnedArgumentCallWriter writer,
    IReplacedInstructionSplicer splicer) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IReturnedArgumentCallFinder _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IReturnedArgumentCallWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IReplacedInstructionSplicer _splicer = splicer ?? throw new ArgumentNullException(nameof(splicer));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.LocalSignatureTypes.IsDefault || !body.Instructions.Any(static instruction => VariableAddress.Of(instruction) is not null)) return body;
        var validated = _stacks.Validate(_graphs.Build(body));
        var found = _calls.Find(new(body, validated, _origins.Analyze(validated)));
        if (found.IsEmpty) return body;
        var replaced = new Dictionary<int, ImmutableArray<(CilOperation, CilOperand)>>();
        var types = body.LocalSignatureTypes.ToBuilder();
        foreach (var call in found)
        {
            var (code, local) = _writer.Write(body.Instructions[call.Call].Operation, call, types.Count);
            replaced[call.Call] = code;
            if (local is not null) types.Add(local);
            foreach (var lent in call.Lent)
            {
                replaced[lent.Address] =
                    [(lent.Variable.Argument ? CilOperation.LoadArgument : CilOperation.LoadLocal, body.Instructions[lent.Address].Operand)];
            }
        }
        return _splicer.Splice(body, replaced) with
        {
            Locals = [.. body.Locals, .. types.Skip(body.Locals.Length).Select(static type => type.StackKind)],
            LocalSignatureTypes = types.ToImmutable(),
            // The method's own result is under the address of the next value.
            MaxStack = body.MaxStack + 1,
        };
    }
}
