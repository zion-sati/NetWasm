// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeFacts;

using static KnownArguments.KnownArgumentTestKit;

public sealed class CopyArgumentTypeReaderTests
{
    private static readonly MethodInstanceModel Owner = Method("Owner", 10, 4, returns: false);
    private static readonly MethodInstanceModel Copied = Copy(Owner, new KnownArgument(0, new KnownObjectOrNull(Square)),
        new KnownArgument(1, new KnownExactObject(Circle)), new KnownArgument(2, KnownNull.Instance), new KnownArgument(3, new KnownInt32(4)));

    [Fact]
    public void ACopySaysTheClassesOfItsObjects() => Assert.Equal(
        new Dictionary<int, CliTypeIdentity> { [0] = Square, [1] = Circle }, Read(Body(Copied, Argument(0, 0), Row(CilOperation.Return, 1))));

    [Theory]
    [InlineData(CilOperation.StoreArgument)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AnArgumentTheBodyMayChangeIsLeftOut(CilOperation changes) => Assert.Equal(
        new Dictionary<int, CliTypeIdentity> { [1] = Circle },
        Read(Body(Copied, Row(changes, 1, new CilOperand.Index(0)), Row(CilOperation.Return, 0))));

    [Fact]
    public void ABodyThatIsNoCopySaysNothing()
    {
        var plain = Body(Owner, Row(CilOperation.Return, 0));

        Assert.Empty(Read(plain));
        Assert.Empty(Read(plain with { MethodInstance = null }));
        Assert.Throws<ArgumentNullException>(() => Read(null!));
    }

    private static IReadOnlyDictionary<int, CliTypeIdentity> Read(CilMethodBody body) => new CopyArgumentTypeReader().Read(body);
}
