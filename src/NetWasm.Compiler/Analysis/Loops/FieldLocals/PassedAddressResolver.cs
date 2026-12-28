// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Which field's address is passed does not matter then: Unsafe.Add, a span over it or a pointer reaches its neighbors. A
// reference to an object, unlike an address, can be kept anywhere.
internal sealed class PassedAddressResolver(
    ICalleeKeptAddressReader callees,
    ICallAddressLifetimeReader lifetimes,
    IArgumentTypeReader argumentTypes) : IPassedAddressResolver
{
    private readonly ICalleeKeptAddressReader _callees = callees ?? throw new ArgumentNullException(nameof(callees));
    private readonly ICallAddressLifetimeReader _lifetimes = lifetimes ?? throw new ArgumentNullException(nameof(lifetimes));
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public StructFieldUse Resolve(StructFieldUse use)
    {
        if (use.Callee is not { } callee || !_callees.Keeps(callee, use.Argument)) return use;
        return _argumentTypes.Read(callee, use.Argument)?.StackKind == CliValueKind.ManagedReference || _lifetimes.Outlives(callee)
            ? use with { Kind = StructFieldUseKind.Kept }
            : use with { Path = new([]) };
    }
}
