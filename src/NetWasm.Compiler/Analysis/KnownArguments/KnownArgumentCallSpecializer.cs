// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A direct call (call, or callvirt of a method that is not virtual) that passes a value a copy of the callee is to have
// fixed (IFixedArgumentValueSelector) calls that copy (MethodInstanceModel.KnownArguments): a virtual call on the value
// becomes direct and a null test of it folds (KnownArgumentBodyRewriter), and a constant loads as itself
// (KnownConstantArgumentRewriter). It runs on copies too, so a copy passes its values on to its callees.
// Values are read from the body with each delegate C# caches read as made afresh (CachedDelegateCreationView).
internal sealed class KnownArgumentCallSpecializer(
    IKnownValueBodyAnalyzer analyzer,
    ICalledMethodResolver calledMethods,
    ICachedDelegateCreationView cachedDelegates,
    IKnownConstantDomain constants,
    ITypeFactBodyAnalyzer types,
    IArgumentTypeTestFinder tests,
    IFixedArgumentValueSelector fixedValues) : IMethodRewriteRule
{
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICachedDelegateCreationView _cachedDelegates = cachedDelegates ?? throw new ArgumentNullException(nameof(cachedDelegates));
    private readonly IKnownConstantDomain _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    private readonly ITypeFactBodyAnalyzer _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IArgumentTypeTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IFixedArgumentValueSelector _fixedValues =
        fixedValues ?? throw new ArgumentNullException(nameof(fixedValues));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual) ||
            !body.Instructions.Any(instruction => instruction.Operation is CilOperation.LoadNull or CilOperation.NewObject ||
                instruction.Operation == CilOperation.LoadArgument && body.MethodInstance?.KnownArguments is not null ||
                instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction)?.Definition.Name == "get_Default") &&
            !PassesConstants(body) && !PassesTestedReferences(body))
        {
            return body;
        }

        var analyzed = _analyzer.Analyze(_cachedDelegates.AsCreated(body),
            body.MethodInstance?.KnownArguments?.Arguments.Select(static argument => argument.Index) ?? []);
        var types = new Lazy<TypeFactBody>(() => _types.Analyze(body));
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
            var count = callee.ArgumentCount;
            List<KnownArgument>? known = null;
            for (var argument = 0; argument < count; argument++)
            {
                var producer = analyzed.Origins.Producer(call.Offset, stack.Length - count + argument);
                if (_fixedValues.Select(analyzed, types, new(index, callee, argument, producer)) is { } value)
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

    // Whether the body has a direct call to a method that tests the type of an argument.
    private bool PassesTestedReferences(CilMethodBody body) =>
        body.Instructions.Any(instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            _calledMethods.Resolve(instruction) is { } callee &&
            Enumerable.Range(0, callee.ArgumentCount).Any(argument => !_tests.Find(callee, argument).IsEmpty));

    // Whether the body has a constant and a direct call to a method with a parameter a constant can be fixed to: ldc.i4 is
    // in most bodies, so only these are read for constants.
    private bool PassesConstants(CilMethodBody body) =>
        body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadInt32) &&
        body.Instructions.Any(instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual &&
            _calledMethods.Resolve(instruction) is { } callee &&
            callee.Signature.ParameterSignatureTypes.Any(_constants.Admits));
}
