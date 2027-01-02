// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// A direct call that passes a delegate a local holds calls a copy of the callee with the delegate fixed, where the callee
// profits (IKnownArgumentProfitClassifier). The local holds a delegate the method makes, or reads from the field C# caches
// it in, as HeldDelegateCallFinder follows it. KnownArgumentCallSpecializer does the same for a value the method passes on
// from its own arguments or makes for the call; an object replaced by its locals leaves its delegate in one.
internal sealed class HeldDelegateArgumentRewriter(
    ICalledMethodResolver calledMethods,
    ICachedDelegateCreationView cachedDelegates,
    IKnownValueBodyAnalyzer locals,
    IKnownArgumentValueReader values,
    IKnownArgumentProfitClassifier profits) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICachedDelegateCreationView _cachedDelegates = cachedDelegates ?? throw new ArgumentNullException(nameof(cachedDelegates));
    private readonly IKnownValueBodyAnalyzer _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IKnownArgumentValueReader _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IKnownArgumentProfitClassifier _profits = profits ?? throw new ArgumentNullException(nameof(profits));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var held = HeldDelegates(body);
        if (held.Length == 0) return body;
        KnownValueBody? analyzed = null;
        CilInstruction[]? rewritten = null;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (Callee(body.Instructions[index], held) is not { } callee) continue;
            analyzed ??= _locals.Analyze(_cachedDelegates.AsCreated(body), held.Select(static local => local.Index));
            var known = Known(analyzed, index, callee);
            if (known.Length == 0) continue;
            rewritten ??= [.. body.Instructions];
            rewritten[index] = body.Instructions[index] with
            {
                Operand = new CilOperand.MethodInstance(callee with { KnownArguments = KnownArgumentSet.Of(known) }),
            };
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    // The locals of a delegate type the body makes a delegate of.
    private (int Index, CliTypeIdentity Type)[] HeldDelegates(CilMethodBody body)
    {
        var made = body.Instructions.Zip(body.Instructions.Skip(1))
            .Where(static pair => pair.First.Operation == CilOperation.LoadFunction && pair.Second.Operation == CilOperation.NewObject)
            .Select(pair => _calledMethods.Resolve(pair.Second)?.DeclaringType).ToHashSet();
        return made.Count == 0
            ? []
            : [.. body.LocalSignatureTypes.Select(static (type, index) => (index, type)).Where(local => made.Contains(local.type))];
    }

    // The method a direct call calls, when it takes a delegate of a type held and is no copy yet.
    private MethodInstanceModel? Callee(CilInstruction call, (int Index, CliTypeIdentity Type)[] held) =>
        call.Operation is CilOperation.Call or CilOperation.CallVirtual &&
        _calledMethods.Resolve(call) is { KnownArguments: null } callee &&
        !(call.Operation == CilOperation.CallVirtual && callee.Definition.IsVirtual) &&
        callee.Signature.ParameterSignatureTypes.Any(type => held.Any(local => local.Type == type))
            ? callee
            : null;

    private KnownArgument[] Known(KnownValueBody body, int call, MethodInstanceModel callee)
    {
        var offset = body.Body.Instructions[call].Offset;
        if (!body.Validated.InstructionEntryStacks.TryGetValue(offset, out var stack)) return [];
        var known = new List<KnownArgument>();
        for (var argument = 0; argument < callee.ArgumentCount; argument++)
        {
            if (body.Origins.Producer(offset, stack.Length - callee.ArgumentCount + argument) is { } producer &&
                _values.Read(body, producer) is KnownDelegateObject value &&
                _profits.Profits(callee, argument, value))
            {
                known.Add(new(argument, value));
            }
        }
        return [.. known];
    }
}
