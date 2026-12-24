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

// Records the draft it is given and returns an empty body.
internal sealed class RecordingLayout : ICilBodyLayout
{
    public static readonly CilMethodBody Laid = Body();

    public List<(CilBodyDraft Draft, MethodInstanceModel Method, int MaxStack)> Drafts { get; } = [];

    public CilMethodBody Lay(CilBodyDraft draft, MethodInstanceModel method, int maxStack)
    {
        Drafts.Add((draft, method, maxStack));
        return Laid;
    }
}
