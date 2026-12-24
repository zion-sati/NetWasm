// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootSourceLocalFinder(ITargetLayout layouts) : IRootSourceLocalFinder
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public int Find(MethodEmissionContext context, RootSource source) =>
        source.Kind switch
        {
            RootSourceKind.Argument => context.ArgumentLocal(source.Index),
            RootSourceKind.Local => context.LocalBase + source.Index,
            RootSourceKind.EvaluationStack => StackLocal(
                context,
                source.Index,
                source.IsIndirect
                    ? CliValueKind.ManagedAddress
                    : CliValueKind.ManagedReference),
            RootSourceKind.ManagedAddressArgument =>
                context.ArgumentLocal(source.Index),
            RootSourceKind.ManagedAddressLocal => context.LocalBase + source.Index,
            RootSourceKind.ManagedAddressEvaluationStack => StackLocal(
                context,
                source.Index,
                CliValueKind.ManagedAddress),
            RootSourceKind.AllocationTemporary => context.ObjectTemporary,
            _ => throw new InvalidOperationException($"Unknown root source {source.Kind}."),
        };

    private int StackLocal(MethodEmissionContext context, int slot, CliValueKind type) =>
        WasmLocalLayoutPlanner.GetEvaluationStackLocal(context.StackLocals, slot, type, _layouts.Target);
}
