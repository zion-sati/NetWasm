// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.ImportReading;

// What a reached method's import asks of the program, as its readers add to it.
internal sealed class ReachabilityRequirements
{
    public ImmutableArray<CliTypeIdentity>.Builder ConstructedTypes { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
    public ImmutableArray<CliTypeIdentity>.Builder AllocatedTypes { get; } = ImmutableArray.CreateBuilder<CliTypeIdentity>();
    public ImmutableArray<EntityKey>.Builder Types { get; } = ImmutableArray.CreateBuilder<EntityKey>();
    public ImmutableArray<FieldInstanceModel>.Builder Fields { get; } = ImmutableArray.CreateBuilder<FieldInstanceModel>();
    public ImmutableArray<MethodInstanceModel>.Builder EnqueuedMethods { get; } = ImmutableArray.CreateBuilder<MethodInstanceModel>();
    public ImmutableArray<ReachabilityExceptionRequirement>.Builder Exceptions { get; } =
        ImmutableArray.CreateBuilder<ReachabilityExceptionRequirement>();
    public ImmutableArray<HostCallbackDeclaration>.Builder HostCallbacks { get; } = ImmutableArray.CreateBuilder<HostCallbackDeclaration>();
}
