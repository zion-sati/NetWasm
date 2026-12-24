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

public sealed class ReplacementLabelerTests
{
    // A fold's branch, written against MoveNext's offsets, branches to the label of the instruction it named; a local
    // instruction names the draft's local; anything else stays as it is.
    [Fact]
    public void AReplacementIsWrittenInTheDraftsTerms()
    {
        var label = new CilBodyLabel();
        var local = new CilBodyLocal(CliTypeIdentity.Primitive("int", CliValueKind.I4));
        var labels = ImmutableDictionary<int, CilBodyLabel>.Empty.Add(3, label);

        Assert.Equal(new CilBodyElement.Branch(CilOperation.Branch, label),
            new ReplacementLabeler().Label(new CilBodyElement.Instruction(CilOperation.Branch, To(3)), [local], labels));
        Assert.Equal(new CilBodyElement.LocalInstruction(CilOperation.StoreLocal, local),
            new ReplacementLabeler().Label(new CilBodyElement.Instruction(CilOperation.StoreLocal, Slot(0)), [local], labels));
        var pop = new CilBodyElement.Instruction(CilOperation.Pop, None);
        Assert.Same(pop, new ReplacementLabeler().Label(pop, [local], labels));
    }

    [Fact]
    public void LabelsAreRequired() => Assert.Throws<ArgumentNullException>("labels", () =>
        new ReplacementLabeler().Label(new CilBodyElement.SuspensionReturn(), [], null!));
}
