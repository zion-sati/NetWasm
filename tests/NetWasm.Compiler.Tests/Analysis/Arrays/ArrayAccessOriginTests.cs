// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;

// An origin is known when it names a slot or a constant; a row x[i] is neither. A row mentions its array and index
// slots, and is exposed when either is.
public sealed class ArrayAccessOriginTests
{
    [Fact]
    public void AnOriginIsKnownWhenItNamesASlotOrAConstant()
    {
        Assert.True(From(Arg(1), 2).Known);
        Assert.True(Constant(0).Known);
        Assert.False(ArrayAccessOrigin.Unknown.Known);
        Assert.False(RowOf(Arg(0), From(Arg(1))).Known);
        Assert.Equal(default, ArrayAccessOrigin.Unknown);
    }

    [Fact]
    public void ARowMentionsItsArrayAndItsIndexSlot()
    {
        var row = Row(Arg(0), From(Local(1), 1));

        Assert.True(row.Mentions(Arg(0)));
        Assert.True(row.Mentions(Local(1)));
        Assert.False(row.Mentions(Arg(1)));
        Assert.False(Row(Arg(0), Constant(2)).Mentions(Local(1)));
    }

    [Fact]
    public void ARowIsExposedWhenItsArrayOrIndexSlotIs()
    {
        var row = Row(Arg(0), From(Local(1)));

        Assert.True(row.Exposed([Arg(0)]));
        Assert.True(row.Exposed([Local(1)]));
        Assert.False(row.Exposed([Arg(1)]));
        Assert.False(Row(Arg(0), Constant(2)).Exposed([Local(1)]));
    }
}
