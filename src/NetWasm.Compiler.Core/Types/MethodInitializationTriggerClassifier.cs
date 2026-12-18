// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core.Types;

// Whether invoking the method runs its type's initializer first (ECMA-335 I.8.9.5). Only a type whose initializer runs
// at a precise point has one to run: a type that is not beforefieldinit but declares no .cctor, as Roslyn's
// <PrivateImplementationDetails>, triggers nothing, and the emitters guard it with nothing
// (StaticInitializerGuardResolver).
public sealed class MethodInitializationTriggerClassifier(
    ITypeRepository types,
    IPreciseStaticConstructorClassifier constructors) :
    IMethodInitializationTriggerClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IPreciseStaticConstructorClassifier _constructors = constructors ??
        throw new ArgumentNullException(nameof(constructors));

    public bool Classify(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Name == ".cctor")
            return false;

        var owner = _types.GetTypeDefinition(method.DeclaringType);
        // ECMA-335 I.8.9.5: strict initialization also precedes constructors
        // and value-type instance/virtual calls. Default-value creation is not
        // a method invocation and must not trigger initialization here.
        return (method.IsStatic || method.Name == ".ctor" || owner.IsValueType) && _constructors.Classify(owner);
    }
}
