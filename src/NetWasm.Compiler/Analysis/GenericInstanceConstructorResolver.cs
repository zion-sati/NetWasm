// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class GenericInstanceConstructorResolver(
    ISymbolFormatter symbols,
    ITypeDefinitionResolver definitions,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    IClosedGenericConstraintClassifier constraints) : IGenericInstanceConstructorResolver
{
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly IClosedGenericConstraintClassifier _constraints = constraints ?? throw new ArgumentNullException(nameof(constraints));

    public MethodInstanceModel? Resolve(ImmutableArray<CliTypeIdentity> types)
    {
        var generic = types[0];
        var arguments = types[1..];
        if (generic.Shape != CliTypeShape.Named || arguments.Any(static argument => argument.ContainsGenericParameters))
        {
            return null;
        }
        var definition = _definitions.ResolveTypeIdentity(generic);
        if (definition.GenericArity != arguments.Length || definition.IsValueType || definition.IsInterface || definition.IsAbstract)
        {
            return null;
        }
        var closed = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), arguments);
        var constructor = definition.Methods
            .Select(_methods.GetMethod)
            .SingleOrDefault(static method => method is { Name: ".ctor", IsStatic: false, IsPublic: true } &&
                method.Signature.ParameterTypes.IsEmpty);
        if (constructor is null || !_constraints.Satisfies(closed))
        {
            return null;
        }
        return _methodInstances.ResolveMethodInstance(
            constructor.Key.Assembly,
            constructor.Key.MetadataToken,
            _symbols.Format(constructor),
            0,
            new CliGenericContext(arguments, [])) with
        {
            DeclaringType = closed,
        };
    }
}
