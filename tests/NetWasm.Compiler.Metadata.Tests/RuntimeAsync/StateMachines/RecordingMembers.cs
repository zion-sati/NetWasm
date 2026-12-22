// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

// Resolves every member to one method, and records what was asked.
internal sealed class RecordingMembers(MethodInstanceModel method) : IRuntimeAsyncMemberResolver
{
    public List<RuntimeAsyncMember> Asked { get; } = [];

    public EntityKey AsyncHelpers => throw new NotSupportedException();

    public TypeDefinitionModel Exception => throw new NotSupportedException();

    public FieldInstanceModel ContextsChanged => throw new NotSupportedException();

    public MethodInstanceModel Resolve(RuntimeAsyncMember member)
    {
        Asked.Add(member);
        return method;
    }
}
