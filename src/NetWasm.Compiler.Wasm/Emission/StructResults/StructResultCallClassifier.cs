// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// Whether a call's value-type result comes back as its type's result convention says (in Wasm results, for a shape the
// classifier accepts), so the caller may keep it in lanes: a call to the method's own body, or a delegate's Invoke,
// whose invoke helper returns as Invoke's signature does. A method the compiler expands in place and an import move
// their values their own way.
internal interface IStructResultCallClassifier
{
    bool ReturnsByConvention(MethodInstanceModel called);
}

internal sealed class StructResultCallClassifier(IStructConventionCallClassifier calls, ITypeClassifier types)
    : IStructResultCallClassifier
{
    private readonly IStructConventionCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ITypeClassifier _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool ReturnsByConvention(MethodInstanceModel called)
    {
        ArgumentNullException.ThrowIfNull(called);
        var definition = called.Definition;
        // As CallEmissionKindResolver tells a delegate's Invoke: an import first, then the delegate type's Invoke.
        return _calls.CallsBody(called) ||
            definition.NativeImport is null && definition.Name == "Invoke" && _types.IsDelegateType(definition.DeclaringType);
    }
}
