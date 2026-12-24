// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// The methods a managed calli may reach through its pointer. ECMA-335 requires the pointer's method to be
// method-signature compatible-with the call site (III.3.20, I.8.7.1), not identical to it: C# converts
// delegate*<object, string> to delegate*<string, object> (a parameter contravariant, the return covariant, as an
// implicit reference conversion allows), and the call then reaches a method whose reference types differ from the
// call site's. Every reference has the same representation, so a target is admitted when each value that is not a
// reference has the call site's type and each reference meets a reference, as DelegateBindingPlanner files targets.
// This admits more than the conversions C# allows; the pointer's value, not this set, picks the method called, so a
// wider set only adds cases to the search.
internal sealed class CallIndirectTargetMatcher : ICallIndirectTargetMatcher
{
    public bool Matches(MethodSignatureModel target, MethodSignatureModel callSite)
    {
        var parameters = target.ParameterSignatureTypes;
        var arguments = callSite.ParameterSignatureTypes;
        if (parameters.Length != arguments.Length || !Admits(target.ReturnSignatureType, callSite.ReturnSignatureType))
        {
            return false;
        }
        for (var index = 0; index < parameters.Length; index++)
        {
            if (!Admits(parameters[index], arguments[index]))
            {
                return false;
            }
        }
        return true;
    }

    private static bool Admits(CliTypeIdentity target, CliTypeIdentity callSite) =>
        target.Equals(callSite) ||
        target.StackKind == CliValueKind.ManagedReference && callSite.StackKind == CliValueKind.ManagedReference;
}
