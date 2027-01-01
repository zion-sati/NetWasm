// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ReturnedArguments.ReturnedArgumentsKit;

namespace NetWasm.Compiler.Tests.Analysis.ReturnedArguments;

public sealed class ReturnedValueCounterTests
{
    private readonly ReturnedValueCounter _counter = new(new Shapes());

    [Fact]
    public void AValueCountsItsParts()
    {
        Assert.Equal(0, _counter.Count(ReturnedArgumentsKit.Void));
        Assert.Equal(1, _counter.Count(Number));
        Assert.Equal(1, _counter.Count(Wide));
        Assert.Equal(1, _counter.Count(CliTypeIdentity.FromStackKind(CliValueKind.F4)));
        Assert.Equal(1, _counter.Count(CliTypeIdentity.FromStackKind(CliValueKind.F8)));
        Assert.Equal(1, _counter.Count(CliTypeIdentity.FromStackKind(CliValueKind.NativeInt)));
        Assert.Equal(1, _counter.Count(Text));
        Assert.Equal(2, _counter.Count(Pair));
    }

    // A reference, a struct of more parts, one that declares its size, one that does not split, and a type parameter.
    [Fact]
    public void AnyOtherStaysInMemory()
    {
        Assert.Null(_counter.Count(Ref(Number)));
        Assert.Null(_counter.Count(Large));
        Assert.Null(_counter.Count(Named("Sized")));
        Assert.Null(_counter.Count(Named("Whole")));
        Assert.Null(_counter.Count(CliTypeIdentity.GenericParameter(true, 0)));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedValueCounter(null!));
        Assert.Throws<ArgumentNullException>(() => _counter.Count(null!));
    }

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, isValueType: true);

    private sealed class Shapes : IStructSplitShapes
    {
        public StructSplitShape? Shape(CliTypeIdentity type) => type.FullName switch
        {
            "Fixture.Pair" => new([], false, 2),
            "Fixture.Large" => new([], false, 3),
            "Fixture.Sized" => new([], true, 2),
            _ => null,
        };
    }
}
