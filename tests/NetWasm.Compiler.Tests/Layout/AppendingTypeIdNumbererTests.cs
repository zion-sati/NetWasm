// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests.Layout;

// The running program has Object (1, with every type below it), Dog (2) and Gone (3).
public sealed class AppendingTypeIdNumbererTests
{
    private static readonly ImmutableDictionary<string, TypeNumber> Running = ImmutableDictionary<string, TypeNumber>.Empty
        .Add("Object", new(1, 3)).Add("Dog", new(2, 2)).Add("Gone", new(3, 3));

    [Fact]
    public void ARunningTypeKeepsItsNumberAndTheOthersFollow()
    {
        var numbers = new AppendingTypeIdNumberer(Running).Number([new(7, 1, "Cat"), new(1, 0, "Object"), new(4, 1, "Bird"), new(9, 1, "Dog")]);

        Assert.Equal(new(1, 3), numbers[1]);
        Assert.Equal(new(2, 2), numbers[9]);
        Assert.Equal(new(4, 4), numbers[4]);
        Assert.Equal(new(5, 5), numbers[7]);
    }

    [Fact]
    public void AProgramThatTakesNoOthersPlaceIsNumberedInPreorder()
    {
        var factory = new TypeIdNumbererFactory();

        Assert.IsType<PreorderTypeIdNumberer>(factory.Create(ProgramNumbers.None));
        Assert.IsType<AppendingTypeIdNumberer>(factory.Create(ProgramNumbers.None with { Types = Running }));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("running", () => new AppendingTypeIdNumberer(null!));
        Assert.Throws<ArgumentNullException>("types", () => new AppendingTypeIdNumberer(Running).Number(null!));
        Assert.Throws<ArgumentNullException>("numbers", () => new TypeIdNumbererFactory().Create(null!));
    }
}
