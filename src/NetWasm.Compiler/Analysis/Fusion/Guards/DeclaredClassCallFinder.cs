// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// `foreach (var x in (IEnumerable<T>)list)`: a List is almost always one, but a class may extend it and give the interface
// another enumerator. Only calls without arguments, so the receiver is all there is to keep until the class is known.
internal sealed class DeclaredClassCallFinder(
    ICalledMethodResolver calledMethods,
    ITypeDefinitionResolver typeDefinitions,
    ITypeFactBodyAnalyzer analyzer,
    IReferenceTypeFactReader facts,
    IExactTargetResolver targets,
    IObjectFactoryClassifier factories) : IDeclaredClassCallFinder
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeFactBodyAnalyzer _analyzer = analyzer ?? throw new ArgumentNullException(nameof(analyzer));
    private readonly IReferenceTypeFactReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IExactTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IObjectFactoryClassifier _factories = factories ?? throw new ArgumentNullException(nameof(factories));

    public ImmutableArray<DeclaredClassCall> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        TypeFactBody? analyzed = null;
        var found = ImmutableArray.CreateBuilder<DeclaredClassCall>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (CalledForAnObject(body.Instructions[index]) is { } declared &&
                CilPrefixes.FirstOf(body.Instructions, index) == index && CallStops.After(body, index) is not { RuledOut: true } &&
                _facts.Read(analyzed ??= _analyzer.Analyze(body), index) is { IsExact: false, Type: var type } && IsClass(type) &&
                _targets.Resolve(declared, type) is { } own && _factories.Makes(own))
            {
                found.Add(new(index, type, own));
            }
        }

        return found.ToImmutable();
    }

    // One an object can be of. An array's interfaces have no method of the array to call.
    private bool IsClass(CliTypeIdentity type) =>
        type is { IsValueType: false, ContainsGenericParameters: false, Shape: not (CliTypeShape.SzArray or CliTypeShape.Array) } &&
        _typeDefinitions.ResolveTypeIdentity(type) is { IsInterface: false, IsAbstract: false };

    private MethodInstanceModel? CalledForAnObject(CilInstruction instruction) =>
        instruction.Operation == CilOperation.CallVirtual &&
        _calledMethods.Resolve(instruction) is { ArgumentCount: 1, Definition.IsVirtual: true, Signature.ReturnType: CliValueKind.ManagedReference } declared &&
        _typeDefinitions.ResolveTypeIdentity(declared.DeclaringType).IsInterface
            ? declared
            : null;
}
