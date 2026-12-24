// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class StaticDataRoomReaderTests
{
    [Fact]
    public void TheRoomIsTheInitialDatasLength()
    {
        Assert.Equal(16, Read(Table(16)));
        Assert.Null(Read(Table(0)));
        Assert.Null(Read(Table(16) with { Operation = CilOperation.LoadStaticField }));
        Assert.Null(Read(Op(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(new(Assembly, 0x04000001)))));
    }

    [Fact]
    public void AnInstructionIsRequired() => Assert.Throws<ArgumentNullException>("instruction", () => Read(null!));

    private static int? Read(CilInstruction instruction) => new StaticDataRoomReader().Read(instruction);
}
