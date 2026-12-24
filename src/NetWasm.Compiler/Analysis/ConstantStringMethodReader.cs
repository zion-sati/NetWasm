// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Reads a method as its body is past the branches the project's feature switches decide (ConstantStringCallRewriter).
internal sealed class ConstantStringMethodReader(
    ICalledMethodResolver calledMethods,
    ICalleeMethodBodyReader calleeBodies,
    ISwitchDecidedBranchPruner pruner,
    LibraryMessages.ILookupResultReader lookups,
    ITypeRepository types,
    IPreciseStaticConstructorClassifier constructors) : IConstantStringMethodReader
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ?? throw new ArgumentNullException(nameof(calleeBodies));
    private readonly ISwitchDecidedBranchPruner _pruner = pruner ?? throw new ArgumentNullException(nameof(pruner));
    private readonly LibraryMessages.ILookupResultReader _lookups = lookups ?? throw new ArgumentNullException(nameof(lookups));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IPreciseStaticConstructorClassifier _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    private readonly ConcurrentDictionary<EntityKey, string?> _constants = new();

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var definition = method.Definition;
        if (!definition.IsStatic || definition.IsVirtual || definition.GenericArity != 0 ||
            !method.DeclaringType.TypeArguments.IsEmpty || !definition.Signature.ParameterSignatureTypes.IsEmpty || definition.IsNoInlining ||
            definition.Signature.ReturnSignatureType.CanonicalName != "primitive:string")
        {
            return null;
        }
        return _constants.GetOrAdd(definition.Key, _ => Constant(method));
    }

    private string? Constant(MethodInstanceModel method)
    {
        if (_constructors.Classify(_types.GetTypeDefinition(method.Definition.DeclaringType)) ||
            !_calleeBodies.TryReadMethodBody(method, out var body))
        {
            return null;
        }
        var instructions = _pruner.Prune(body).Instructions.Where(instruction => instruction.Operation != CilOperation.Nop).Take(3).ToArray();
        return instructions switch
        {
            [{ Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var value } }, { Operation: CilOperation.Return }, ..] => value,
            [{ Operation: CilOperation.LoadString, Operand: CilOperand.UserString { Value: var key } }, { Operation: CilOperation.Call } lookup,
            { Operation: CilOperation.Return }] when _calledMethods.Resolve(lookup) is { } called => _lookups.Read(called, key),
            _ => null,
        };
    }
}
