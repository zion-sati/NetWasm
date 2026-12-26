// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshFieldDefaultReaderTests
{
    private static readonly CliTypeIdentity Boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("f8", CliValueKind.F8);
    private static readonly CliTypeIdentity Native = CliTypeIdentity.Primitive("i", CliValueKind.NativeInt);
    private static readonly FreshFieldDefaultReader Reader = new();

    [Fact]
    public void AFieldStartsAtItsTypesDefault()
    {
        Assert.Equal(Zero, Reader.Read(Boolean));
        Assert.Equal(new FreshValue.Constant(CilOperation.LoadInt64, new CilOperand.ConstantI8(0)), Reader.Read(Int64));
        Assert.Equal(Null, Reader.Read(Reference));
        Assert.All([Single, Double, Point, Native], static type => Assert.Null(Reader.Read(type)));
    }

    [Fact]
    public void AMissingTypeIsRefused() => Assert.Throws<ArgumentNullException>(() => Reader.Read(null!));
}
