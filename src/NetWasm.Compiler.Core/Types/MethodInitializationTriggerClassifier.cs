// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Core.Types;

// With the methods, a type that declares no type initializer triggers nothing: ECMA-335 I.8.9.5 runs a type's
// initializer, and there is none to run, as Roslyn's <PrivateImplementationDetails> and a static class without static
// fields declare none, though neither is beforefieldinit. The emitters guard such a type with nothing
// (StaticInitializerGuardResolver). Without them, every strict type counts as one that may.
public sealed class MethodInitializationTriggerClassifier(ITypeRepository types, IMethodRepository? methods = null) :
    IMethodInitializationTriggerClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Classify(MethodDefinitionModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Name == ".cctor")
            return false;

        var owner = _types.GetTypeDefinition(method.DeclaringType);
        // ECMA-335 I.8.9.5: strict initialization also precedes constructors
        // and value-type instance/virtual calls. Default-value creation is not
        // a method invocation and must not trigger initialization here.
        return !owner.IsBeforeFieldInit &&
            (method.IsStatic || method.Name == ".ctor" || owner.IsValueType) &&
            // A type initializer is a method named .cctor; without one there is nothing to run before the call.
            (methods is null || owner.Methods.Any(key => methods.GetMethod(key).Name == ".cctor"));
    }
}
