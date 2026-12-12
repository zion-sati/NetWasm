// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

// RuntimeHelpers.IsDefaultOrder, which CoreLib's sorts ask before sorting with a comparison or comparer: its argument
// popped and its answer pushed. True where what is passed orders T as T's default comparer does
// (IDefaultOrderClassifier), so the sort takes T's typed path, and false everywhere else, before reachability, so a
// sort the compiler cannot answer for never reaches the typed path. A comparison is known as a known-argument copy
// knows it (KnownArgumentValueReader): a delegate over a method, whose last two parameters take the values (a static
// method, or one closed over its first argument or its target). A comparer of a value type is known by its type, and
// is read as the IComparer<T>.Compare dispatch reaches on it (IComparerCompareResolver); a comparer of a reference
// type is not read.
//
// The answer depends on the comparison's IL, not only on its identity, so it is read only where the compile analyzes
// across methods (KnownArgumentSpecializationPolicy.Copies): there each method's code is derived from the whole program
// on every compile, and the early cutoff, which re-emits only edited methods, serves none of those compiles.
internal sealed class DefaultOrderCallRewriter(
    ICalledMethodResolver calledMethods,
    ISymbolFormatter symbols,
    IKnownValueBodyAnalyzer analyzer,
    IKnownArgumentValueReader values,
    IComparerCompareResolver comparers,
    IDefaultOrderClassifier classifier) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IKnownValueBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IComparerCompareResolver _comparers = comparers ?? throw new ArgumentNullException(nameof(comparers));
    private readonly IDefaultOrderClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        List<CilInstruction>[]? replacements = null;
        KnownValueBody? analyzed = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var call = body.Instructions[index];
            if (call.Operation != CilOperation.Call ||
                _calledMethods.Resolve(call) is not { Definition.Name: "IsDefaultOrder", MethodArguments: [var element, ..] } test ||
                _symbols.Format(test.Definition.DeclaringType) != "System.Runtime.CompilerServices.RuntimeHelpers")
            {
                continue;
            }
            var answer = !element.ContainsGenericParameters && Answer(body, index, test, element, ref analyzed);
            replacements ??= [.. body.Instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            replacements[index] =
            [
                call with { Operation = CilOperation.Pop, Operand = new CilOperand.None() },
                call with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(answer ? 1 : 0) },
            ];
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);
    }

    // Whether the comparison or comparer the call passes orders the element type as its default comparer does.
    private bool Answer(CilMethodBody body, int call, MethodInstanceModel test, CliTypeIdentity element, ref KnownValueBody? analyzed)
    {
        if (test.MethodArguments is [_, var comparer])
        {
            return comparer is { IsValueType: true, ContainsGenericParameters: false } &&
                _comparers.Resolve(comparer, element) is { } compare &&
                _classifier.OrdersAsDefault(compare, 1, element);
        }
        return Passed(body, call, ref analyzed) is KnownDelegateObject { Method: var method } &&
            method.Signature.ParameterTypes.Length is var parameters &&
            (method.Definition.IsStatic ? parameters - 2 : parameters - 1) is var first and >= 0 &&
            _classifier.OrdersAsDefault(method, first, element);
    }

    // The value the call's one argument is, where the compiler knows it: none for a call no path reaches, which has no
    // entry stack, or for a value two paths push.
    private KnownValue? Passed(CilMethodBody body, int call, ref KnownValueBody? analyzed)
    {
        analyzed ??= _analyzer.Analyze(body,
            body.MethodInstance?.KnownArguments?.Arguments.Select(static argument => argument.Index) ?? []);
        var offset = body.Instructions[call].Offset;
        return analyzed.Validated.InstructionEntryStacks.TryGetValue(offset, out var stack) &&
            analyzed.Origins.Producer(offset, stack.Length - 1) is { } producer
                ? _values.Read(analyzed, producer)
                : null;
    }
}
