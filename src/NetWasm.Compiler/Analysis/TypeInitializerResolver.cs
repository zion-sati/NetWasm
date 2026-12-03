// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The type initializer a type's first use must run: its .cctor, unless it has none or the one it has changes nothing
// (IEffectFreeTypeInitializerClassifier). Every static call and static field access asks, in every closure round, and
// the answer is the metadata's, so each type is resolved once per compilation.
internal interface ITypeInitializerResolver
{
    MethodDefinitionModel? Resolve(TypeDefinitionModel type);
}

internal sealed class TypeInitializerResolver(
    IMethodRepository methods,
    IEffectFreeTypeInitializerClassifier effectFreeInitializers) : ITypeInitializerResolver
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IEffectFreeTypeInitializerClassifier _effectFreeInitializers = effectFreeInitializers ??
        throw new ArgumentNullException(nameof(effectFreeInitializers));
    private readonly ConcurrentDictionary<EntityKey, MethodDefinitionModel?> _initializers = new();

    public MethodDefinitionModel? Resolve(TypeDefinitionModel type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _initializers.GetOrAdd(type.Key, static (_, state) => state.Self.Find(state.Type), (Self: this, Type: type));
    }

    private MethodDefinitionModel? Find(TypeDefinitionModel type)
    {
        var initializer = type.Methods.Select(_methods.GetMethod).SingleOrDefault(candidate => candidate.Name == ".cctor");
        return initializer is null || _effectFreeInitializers.Classify(initializer) ? null : initializer;
    }
}
