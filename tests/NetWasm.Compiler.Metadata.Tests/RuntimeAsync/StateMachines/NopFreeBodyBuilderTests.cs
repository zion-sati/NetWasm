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

public sealed class NopFreeBodyBuilderTests
{
    private readonly RecordingLayout _layout = new();

    private CilMethodBody Build(CilMethodBody body) => new NopFreeBodyBuilder(_layout).Build(Method("MoveNext"), body);

    [Fact]
    public void ABodyWithoutNopsIsItself()
    {
        var body = Body((CilOperation.LoadNull, None), (CilOperation.Return, None));

        Assert.Same(body, Build(body));
        Assert.Empty(_layout.Drafts);
    }

    // The label of a nop stays, so a branch to it goes to the next instruction.
    [Fact]
    public void ANopGoesAndItsLabelStays()
    {
        Assert.Same(RecordingLayout.Laid, Build(Body((CilOperation.Branch, To(1)), (CilOperation.Nop, None), (CilOperation.Return, None))));

        var (draft, _, maxStack) = Assert.Single(_layout.Drafts);
        Assert.Equal(4, maxStack);
        Assert.Equal(["Mark #1", "Branch #2", "Mark #2", "Mark #3", "Return", "Mark #4"], Text(draft.Elements));
    }

    // Before the start and end of a try, a filter and a handler.
    [Fact]
    public void ANopBeforeABlocksBoundaryStays()
    {
        var nops = Enumerable.Repeat((CilOperation.Nop, (CilOperand?)None), 8).ToArray();

        Build(Body([.. nops, (CilOperation.Return, None)]) with
        {
            ExceptionRegions = [Region(CilExceptionRegionKind.Filter, 1, 1, 5, 1, filter: 3)],
        });

        Assert.Equal(["Nop 0", "Nop 1", "Nop 2", "Nop 4", "Nop 5", "Return 8"], Assert.Single(_layout.Drafts).Draft.Elements
            .OfType<CilBodyElement.Instruction>().Select(element => $"{element.Operation} {element.Source}"));
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () => Build(null!));
}
