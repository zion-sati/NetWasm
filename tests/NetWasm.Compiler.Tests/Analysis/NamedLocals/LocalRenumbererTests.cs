// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NamedLocals;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.SlotSharingFixtures;

namespace NetWasm.Compiler.Tests.Analysis.NamedLocals;

// The slots rename the locals that instructions, protected regions and pins name, and keep the types of those that stay.
public sealed class LocalRenumbererTests
{
    [Fact]
    public void InstructionsRegionsAndPinsTakeTheNewNumbers()
    {
        var code = new CilBuilder()
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 3)
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 3).Return()
            .Build();
        var body = Body([ObjectType, BoolType, ObjectType, IntType], code) with
        {
            PinnedLocals = [1],
            ExceptionRegions =
            [
                new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, new EntityKey(Assembly, 0x02000009), null) { PassThroughLocal = 3 },
                new(CilExceptionRegionKind.Finally, 2, 1, 3, 1, null, null),
            ],
        };

        var renumbered = new LocalRenumberer().Renumber(body, new([-1, 0, -1, 1], [1, 3]));

        Assert.Equal([BoolType, IntType], renumbered.LocalSignatureTypes);
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], renumbered.Locals);
        Assert.Equal([1, 0, 1], renumbered.Instructions.Where(IsLocal).Select(Local));
        Assert.Equal([0], renumbered.PinnedLocals);
        Assert.Equal([1, null], renumbered.ExceptionRegions.Select(region => region.PassThroughLocal));
    }

    // An argument has numbers of its own, so an instruction that names one is as it was.
    [Fact]
    public void ArgumentsKeepTheirNumbers()
    {
        var body = Body([ObjectType, IntType], new CilBuilder().Local(CilOperation.LoadArgument, 0).Return().Build());

        var renumbered = new LocalRenumberer().Renumber(body, new([-1, 0], [1]));

        Assert.Equal<CilInstruction>(body.Instructions, renumbered.Instructions);
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var renumberer = new LocalRenumberer();

        Assert.Throws<ArgumentNullException>(() => renumberer.Renumber(null!, new([], [])));
        Assert.Throws<ArgumentNullException>(() => renumberer.Renumber(Body([], []), null!));
    }
}
