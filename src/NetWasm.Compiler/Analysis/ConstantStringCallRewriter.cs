// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Replaces a call to a static, parameterless method that returns a string with the string, where the method's body,
// read past the branches the project's feature switches decide, only returns that one constant: an SR member answering
// with its resource key or its text. It runs before the rules that read a constant format, so a message format taken
// from SR reads as the literal it is, as it did when SR held constants. A call that would run its type's class
// constructor at a precise point, to a method marked NoInlining, or to a static virtual method (which answers by the
// type its constrained. prefix names, not by its own default body) stays.
internal sealed class ConstantStringCallRewriter(
    ICalledMethodResolver calledMethods,
    ICalleeMethodBodyReader calleeBodies,
    ISwitchDecidedBranchPruner pruner,
    ITypeRepository types,
    IPreciseStaticConstructorClassifier constructors) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));
    private readonly ISwitchDecidedBranchPruner _pruner = pruner ?? throw new ArgumentNullException(nameof(pruner));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IPreciseStaticConstructorClassifier _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    // By method: the string it returns, or null for one that is not a constant.
    private readonly ConcurrentDictionary<EntityKey, string?> _constants = new();

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(instruction => Constant(instruction) is not null))
        {
            return body;
        }
        return body with
        {
            Instructions = [.. body.Instructions.Select(instruction => Constant(instruction) is { } value
                ? instruction with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(value) }
                : instruction)],
        };
    }

    private string? Constant(CilInstruction instruction)
    {
        if (instruction.Operation != CilOperation.Call || _calledMethods.Resolve(instruction) is not { } method)
        {
            return null;
        }
        var definition = method.Definition;
        if (!definition.IsStatic || definition.IsVirtual || definition.GenericArity != 0 ||
            !method.DeclaringType.TypeArguments.IsEmpty || !definition.Signature.ParameterSignatureTypes.IsEmpty || definition.IsNoInlining ||
            definition.Signature.ReturnSignatureType.CanonicalName != "primitive:string")
        {
            return null;
        }
        return _constants.GetOrAdd(definition.Key, _ => Read(method));
    }

    private string? Read(MethodInstanceModel method)
    {
        if (_constructors.Classify(_types.GetTypeDefinition(method.Definition.DeclaringType)) ||
            !_calleeBodies.TryReadMethodBody(method, out var body))
        {
            return null;
        }
        var instructions = _pruner.Prune(body).Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).Take(2).ToArray();
        return instructions is [{ Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var value } }, { Operation: CilOperation.Return }]
            ? value
            : null;
    }
}
