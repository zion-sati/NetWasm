// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Analysis;

// A structure's delegate field converts both ways: from a native function by the type's stub, and to one by its callback, if it has
// one. A type that takes a class with no native form, as ActivityListener's ExceptionRecorder does, has no stub to build, and a
// callback may not build either. Reached through a marshaller, either would end the compile, so the fields of such a type have no
// marshaller and throw where the program converts one.
internal sealed class MarshallableDelegateResolver(
    INativeDelegateMarshallerResolver marshallers,
    INativeDelegateTypeFinder delegates,
    INativeCallbackFinder callbacks,
    IMethodRepository methods,
    ICalleeMethodBodyReader bodies) : INativeDelegateMarshallerResolver
{
    private readonly INativeDelegateMarshallerResolver _marshallers = marshallers ?? throw new ArgumentNullException(nameof(marshallers));
    private readonly INativeDelegateTypeFinder _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly INativeCallbackFinder _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));

    public CliTypeIdentity? Resolve(CliTypeIdentity delegateType)
    {
        ArgumentNullException.ThrowIfNull(delegateType);
        return _marshallers.Resolve(delegateType) is { } marshaller &&
            _delegates.Find(delegateType) is { NativeDelegateStub: { } stub } && IsBuilt(_methods.GetMethod(stub), delegateType) &&
            (_callbacks.Find(delegateType) is not { } callback || IsBuilt(callback, delegateType))
            ? marshaller
            : null;
    }

    private bool IsBuilt(MethodDefinitionModel method, CliTypeIdentity delegateType) =>
        _bodies.TryReadMethodBody(new MethodInstanceModel(method, delegateType, [], method.Signature), out _);
}
