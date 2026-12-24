// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class ExceptionGetterFinder(IMethodRepository methodRepository, ITypeRepository types) :
    IExceptionGetterFinder
{
    private readonly IMethodRepository _methodRepository = methodRepository ??
        throw new ArgumentNullException(nameof(methodRepository));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public IReadOnlyDictionary<int, int> Find(
        ImmutableArray<ManagedDefinitionEmission> methods,
        IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(functionIndices);
        var tags = Enum.GetValues<ManagedExceptionKind>()
            .ToDictionary(RuntimeExceptionGetters.MethodName, RuntimeExceptionGetters.Tag, StringComparer.Ordinal);
        var getters = new Dictionary<int, int>();
        foreach (var method in methods)
        {
            var definition = _methodRepository.GetMethod(method.MethodKey);
            if (tags.TryGetValue(definition.Name, out var tag) &&
                _types.GetTypeDefinition(definition.DeclaringType).FullName == RuntimeExceptionGetters.TypeName)
            {
                getters.Add(tag, functionIndices.Resolve(method.MethodKey));
            }
        }
        return getters;
    }
}
