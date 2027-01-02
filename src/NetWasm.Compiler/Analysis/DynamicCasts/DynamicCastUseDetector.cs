// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.DynamicCasts;

// By the instructions alone: a cast or an array store, and a call or a function of an interface's method.
internal sealed class DynamicCastUseDetector(ICalledMethodResolver calls, ITypeDefinitionResolver typeDefinitions) : IDynamicCastUseDetector
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ?? throw new ArgumentNullException(nameof(typeDefinitions));

    public bool Detect(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return method.Body.Instructions.Any(instruction => instruction.Operation switch
        {
            CilOperation.CastClass or CilOperation.IsInstance or CilOperation.UnboxAny or CilOperation.StoreArrayElement or
                CilOperation.StoreArrayElementReference => true,
            CilOperation.CallVirtual or CilOperation.LoadVirtualFunction => _calls.Resolve(instruction) is { } called && IsInterface(called.DeclaringType),
            _ => false,
        });
    }

    private bool IsInterface(CliTypeIdentity type) => type.Shape is CliTypeShape.Named or CliTypeShape.GenericInstantiation &&
        _typeDefinitions.ResolveTypeIdentity(type).IsInterface;
}
