// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// Each call gets a step of its own, which reads with the call's chained and keeps.
public sealed class InstanceConstructorStepFactoryTests
{
    private static readonly MethodInstanceModel Chained = Method(2, returns: Void, isStatic: false, name: ".ctor");

    [Fact]
    public void EachCallGetsAStepThatReadsWithItsOwnArguments()
    {
        var factory = new InstanceConstructorStepFactory(new InstanceConstructorStepTests.BaseFields(),
            new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader());
        var keeping = factory.Create(_ => null, _ => true);
        var showing = factory.Create(_ => null, _ => false);
        Assert.NotSame(keeping, showing);
        var call = InstanceConstructorStepTests.Instruction(CilOperation.Call, new CilOperand.MethodInstance(Chained));
        var (kept, _) = InstanceConstructorStepTests.Reading([ConstructorValue.This]);
        Assert.True(keeping.Read(call, Chained, kept));
        Assert.False(kept.Escaped);
        var (shown, _) = InstanceConstructorStepTests.Reading([ConstructorValue.This]);
        Assert.True(showing.Read(call, Chained, shown));
        Assert.True(shown.Escaped);
    }
}
