// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

// Resolves every member to a method named for what was asked, and records what was asked.
internal sealed class FakeRuntimeAsyncMembers : IRuntimeAsyncMemberResolver
{
    public List<string> Asked { get; } = [];

    public EntityKey AsyncHelpers { get; init; } = Key(0x02000010);

    public TypeDefinitionModel Exception { get; } = new(Key(0x02000011), "System", "Exception", false, [], []);

    public FieldInstanceModel ContextsChanged { get; } = Field("Made", Integer);

    public MethodInstanceModel Resolve(RuntimeAsyncMember member)
    {
        var name = member switch
        {
            RuntimeAsyncMember.Named named => named.MethodArguments.IsEmpty
                ? named.Name
                : $"{named.Name}<{string.Join(",", named.MethodArguments.Select(type => type.FullName))}>",
            RuntimeAsyncMember.ForAwaited awaited => $"{awaited.Name}({awaited.Awaited.FullName})",
            RuntimeAsyncMember.Constructor constructor => $".ctor({constructor.Constructed.FullName})",
            _ => member.GetType().Name,
        };
        Asked.Add(name);
        // A constructor takes a delegate (a frame's) or an object and a pointer (a delegate's).
        return Method(name, Class(name), member is RuntimeAsyncMember.Constructor ? [Class("Resume")] : []);
    }
}
