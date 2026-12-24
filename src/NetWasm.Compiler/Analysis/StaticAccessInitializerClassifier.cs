// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An access to a type's static field runs the type's initializer first, unless the emitted code checks none there: the
// type has no initializer that changes anything (ITypeInitializerResolver), or it is not generic and the static data
// holds what its initializer stores (IPreinitializedTypeResolver), as reachability and the program builder decide.
// The type that declares its assembly's module initializer keeps it whatever it stores, and never preinitialized: it
// runs by its own call at startup. A generic type's instantiations each keep their check. Each type is classified once.
internal sealed class StaticAccessInitializerClassifier(
    ITypeRepository types,
    ITypeInitializerResolver initializers,
    Constants.IPreinitializedTypeResolver preinitialized,
    IModuleInitializerResolver modules) : IStaticAccessInitializerClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeInitializerResolver _initializers = initializers ?? throw new ArgumentNullException(nameof(initializers));
    private readonly Constants.IPreinitializedTypeResolver _preinitialized =
        preinitialized ?? throw new ArgumentNullException(nameof(preinitialized));
    private readonly IModuleInitializerResolver _modules = modules ?? throw new ArgumentNullException(nameof(modules));
    private readonly ConcurrentDictionary<EntityKey, bool> _classified = new();

    public bool MayRunInitializer(EntityKey type) =>
        _classified.GetOrAdd(type, static (key, self) => self.Classify(self._types.GetTypeDefinition(key)), this);

    private bool Classify(TypeDefinitionModel type) =>
        _modules.TryResolve(type.Key.Assembly, out var module) && module.DeclaringType == type.Key ||
        _initializers.Resolve(type) is { } initializer &&
        (type.GenericArity > 0 || _preinitialized.Resolve(initializer.Key) is null);
}
