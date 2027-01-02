// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// A delegate type whose Invoke got a native callback has a native form for every argument and its result (DelegateStubLayer).
// Any other, such as an event handler's or Delegate itself, has no marshaller, so a structure that holds one still compiles.
internal sealed class NativeDelegateMarshallerResolver(
    ITypeFinder types,
    ITypeDefinitionResolver typeDefinitions,
    IMethodRepository methods) : INativeDelegateMarshallerResolver
{
    private const string MarshallerName = "System.Runtime.InteropServices.NativeDelegateMarshaller`1";

    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public CliTypeIdentity? Resolve(CliTypeIdentity delegateType)
    {
        ArgumentNullException.ThrowIfNull(delegateType);
        return _typeDefinitions.ResolveTypeIdentity(delegateType).Methods.Select(_methods.GetMethod)
            .Any(static method => method.NativeDelegateCallback is not null)
            ? CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.FromDefinition(_types.FindType(MarshallerName, "a structure's delegate field")), [delegateType])
            : null;
    }
}
