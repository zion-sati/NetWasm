// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedDelegateTargetReaderTests
{
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20);
    private static readonly MethodInstanceModel Known = Method(0x06000002), Earlier = Method(0x06000003), New = Method(0x06000004);
    private static readonly UnitProgramFacts Running = Program() with { CallableMethods = [UnitMethodInstanceCodec.Encode(Known)] };

    [Fact]
    public void TheOnesNoCompileListedFollowTheEarlierOnes()
    {
        var ledger = Ledger with { DelegateTargets = [UnitMethodInstanceCodec.Encode(Earlier)] };

        var targets = new EditedDelegateTargetReader().Read(MakingDelegates(Known, New, Earlier, New), ledger, Running);

        Assert.Equal([Earlier.Definition.Key, New.Definition.Key], targets.Select(static method => method.Definition));
    }

    // Two instantiations of a method are two targets.
    [Fact]
    public void AnInstantiationIsOneOfItsOwn()
    {
        var constructed = Instantiation(Known.Definition.Key.MetadataToken);

        Assert.Equal(UnitMethodInstanceCodec.Encode(constructed).Encoding,
            Assert.Single(new EditedDelegateTargetReader().Read(MakingDelegates(constructed), Ledger, Running)).Encoding);
    }

    [Fact]
    public void AnEditThatMakesNoDelegateChangesNothing()
    {
        var ledger = Ledger with { DelegateTargets = [UnitMethodInstanceCodec.Encode(Earlier)] };

        Assert.Equal(ledger.DelegateTargets, new EditedDelegateTargetReader().Read(MakingDelegates(), ledger, Running));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new EditedDelegateTargetReader();

        Assert.Throws<ArgumentNullException>("analyzed", () => reader.Read(null!, Ledger, Running));
        Assert.Throws<ArgumentNullException>("ledger", () => reader.Read(MakingDelegates(), null!, Running));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(MakingDelegates(), Ledger, null!));
    }

    private static EditedMethods MakingDelegates(params MethodInstanceModel[] callable)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        return Edited(analysis with { Instructions = analysis.Instructions with { CallableMethods = [.. callable] } });
    }
}
