// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A direct call (call, or callvirt of a method that is not virtual) that passes a value the compiler knows on every path
// to it (KnownArgumentValueReader), to a callee that profits from it (KnownArgumentProfitClassifier), calls a copy of
// the callee with that value fixed (MethodInstanceModel.KnownArguments): a virtual call on it becomes direct and a null
// test of it folds (KnownArgumentBodyRewriter), and a constant loads as itself (KnownConstantArgumentRewriter). It runs on copies too, so a copy passes its values on to its callees.
// Values are read from the body with each delegate C# caches read as made afresh (CachedDelegateCreationView).
internal sealed class KnownArgumentCallSpecializer(
    IKnownValueBodyAnalyzer analyzer,
    ICalledMethodResolver calledMethods,
    IKnownArgumentValueReader values,
    IKnownArgumentProfitClassifier profits,
    ICachedDelegateCreationView cachedDelegates,
    IKnownConstantDomain constants) : IMethodRewriteRule
{
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownArgumentProfitClassifier _profits = profits ?? throw new ArgumentNullException(nameof(profits));
    private readonly ICachedDelegateCreationView _cachedDelegates = cachedDelegates ?? throw new ArgumentNullException(nameof(cachedDelegates));
    private readonly IKnownConstantDomain _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual) ||
            !body.Instructions.Any(instruction => instruction.Operation is CilOperation.LoadNull or CilOperation.NewObject ||
                instruction.Operation == CilOperation.LoadArgument && body.MethodInstance?.KnownArguments is not null ||
                instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction)?.Definition.Name == "get_Default") &&
            !PassesConstants(body))
        {
            return body;
        }

        var analyzed = _analyzer.Analyze(_cachedDelegates.AsCreated(body),
            body.MethodInstance?.KnownArguments?.Arguments.Select(static argument => argument.Index) ?? []);
        CilInstruction[]? rewritten = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            if (call.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
                _calledMethods.Resolve(call) is not { } callee ||
                call.Operation == CilOperation.CallVirtual && callee.Definition.IsVirtual ||
                !analyzed.Validated.InstructionEntryStacks.TryGetValue(call.Offset, out var stack))
            {
                continue;
            }
            var count = callee.Signature.ParameterTypes.Length + (callee.Definition.IsStatic ? 0 : 1);
            List<KnownArgument>? known = null;
            for (var argument = 0; argument < count; argument++)
            {
                if (analyzed.Origins.Producer(call.Offset, stack.Length - count + argument) is { } producer &&
                    _values.Read(analyzed, producer) is { } value &&
                    _profits.Profits(callee, argument, value))
                {
                    (known ??= []).Add(new(argument, value));
                }
            }
            if (known is null)
            {
                continue;
            }
            rewritten ??= [.. body.Instructions];
            rewritten[index] = call with
            {
                Operand = new CilOperand.MethodInstance(callee with { KnownArguments = KnownArgumentSet.Of(known) }),
            };
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    // Whether the body has a constant and a direct call to a method with a parameter a constant can be fixed to: ldc.i4 is
    // in most bodies, so only these are read for constants.
    private bool PassesConstants(CilMethodBody body) =>
        body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadInt32) &&
        body.Instructions.Any(instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            _calledMethods.Resolve(instruction) is { } callee &&
            callee.Signature.ParameterSignatureTypes.Any(_constants.Admits));
}
