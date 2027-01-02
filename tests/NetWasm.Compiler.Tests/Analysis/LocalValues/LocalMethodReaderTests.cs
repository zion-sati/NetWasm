// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class LocalMethodReaderTests
{
    [Fact]
    public void SeparatesHiddenLocalsAndWholeInts()
    {
        var body = new IntegerCode().Op(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop).Op(CilOperation.LoadArgumentAddress, 2).Op(CilOperation.Pop)
            .Ld(0).Op(CilOperation.Return).Body([.. Enumerable.Repeat(CliValueKind.I4, 6)]) with
        {
            LocalSignatureTypes = [Type("i4"), Type("i4"), Type("u4"), Type("i2"), Type("bool"), Type("i4")],
            PinnedLocals = [5],
        };

        var method = Methods.Read(body);

        Assert.Same(body, method.Body);
        Assert.Equal([1, 5], method.Hidden.Order());
        Assert.Equal([0, 2], method.Ints.Order());
    }

    // The finally runs on the way from the leave to what follows, and the catch in place of the rest of its block.
    [Theory]
    [InlineData(CilExceptionRegionKind.Finally)]
    [InlineData(CilExceptionRegionKind.Catch)]
    public void ALocalAHandlerStoresIsHidden(CilExceptionRegionKind kind)
    {
        var code = new IntegerCode().Ld(1).Store(0).Ld(2).Store(1).Go(CilOperation.Leave, "after").Label("handler");
        if (kind == CilExceptionRegionKind.Catch) code.Op(CilOperation.Pop);
        code.Ld(7).Store(0);
        if (kind == CilExceptionRegionKind.Catch) code.Go(CilOperation.Leave, "after");
        else code.Op(CilOperation.EndFinally);
        code.Label("after").Ld(3).Store(2).Load(0).Op(CilOperation.Return);

        var method = Methods.Read(Ints(code, code => [new(kind, 0, code["handler"], code["handler"], code["after"] - code["handler"], null, null)]));

        Assert.Equal([0], method.Hidden);
        Assert.Equal([1, 2, 3], method.Ints.Order());
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>("body", () => new LocalMethodReader(new AddressTakenVariableFinder()).Read(null!));
}
