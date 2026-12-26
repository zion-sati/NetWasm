// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>
/// The whole-program plans whose entries name the program's own methods: what a kept compile writes down. A method's
/// emission reads them through <see cref="MethodPlanLookups"/>, so that it depends only on the entries it asks for.
/// </summary>
internal sealed record InstructionModulePlans
{
    public static InstructionModulePlans None { get; } = new();

    public ImmutableDictionary<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration> HostCallbacks { get; init; } =
        ImmutableDictionary<(EntityKey Method, int ParameterIndex), HostCallbackDeclaration>.Empty;

    public IReadOnlyDictionary<EntityKey, JavaScriptAsyncMethodBinding> JavaScriptAsyncBindings { get; init; } =
        ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty;

    public ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan> ObjectArrayDelegateAdapters { get; init; } =
        ImmutableDictionary<string, ObjectArrayDelegateAdapterPlan>.Empty;

    public MemberExecutionPlan MemberExecution { get; init; } = MemberExecutionPlan.Empty;

    public NativeImportPlan NativeImports { get; init; } = NativeImportPlan.Empty;

    public NativeCallbackPlan NativeCallbacks { get; init; } = NativeCallbackPlan.Empty;
}
