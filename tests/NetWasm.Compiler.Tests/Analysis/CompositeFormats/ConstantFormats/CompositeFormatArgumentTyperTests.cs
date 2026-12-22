// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatArgumentTyperTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Id = ImportFixtures.Named("Fixtures", "Id", isValueType: true);
    private static readonly CliTypeIdentity Maybe = ImportFixtures.Named("Fixtures", "Maybe", isValueType: true);
    private static readonly CliTypeIdentity Plain = ImportFixtures.Named("Fixtures", "Plain");
    private static readonly CliTypeIdentity Rich = ImportFixtures.Named("Fixtures", "Rich");

    private readonly NamedTypes _types = new();
    private readonly CompositeFormatArgumentTyper _typer;

    public CompositeFormatArgumentTyperTests() => _typer = new(new ToStringOnly(), new Nullables(), _types);

    [Theory]
    [InlineData(0u, 0u, "FormattedHole`1")]
    [InlineData(1u, 0u, "HexHole`1")]
    [InlineData(1u, 1u, "ItemFormattedHole`1")]
    public void ABoxedIntegerKeepsItsTypeAndItsHoleFollowsItsItemFormat(uint item, uint otherThanHex, string hole)
    {
        var typed = Type(Box(Int, 1), Int, item, otherThanHex);

        Assert.Equal((Int, 1), (typed.Types[0], typed.BoxOf[0]!.Value));
        Assert.Equal([hole], _types.Asked.Select(name => name[(name.LastIndexOf('.') + 1)..]));
    }

    [Fact]
    public void ABoxedStructWithAnItemFormatIsNotWrittenAsHexadecimal()
    {
        var typed = Type(Box(Id, 1), null, item: 1);

        Assert.Equal(Id, typed.Types[0]);
        Assert.Equal("System.Text.ItemFormattedHole`1", _types.Asked[0]);
    }

    [Fact]
    public void ANullableOrOpenBoxIsFormattedAsAnObject()
    {
        foreach (var boxed in new[] { Maybe, CliTypeIdentity.GenericParameter(false, 0), Plain })
        {
            var typed = Type(Box(boxed, 1), null);

            Assert.Equal((AnyReference, null), (typed.Types[0], typed.BoxOf[0]));
        }
    }

    [Fact]
    public void ABoxSomethingElseReadsStays()
    {
        // A dup's copy, not the box, is what the call reads.
        var scan = Scan([4], Text("{0}", 0), Box(Int, 1), Op(CilOperation.Duplicate, 2), Op(CilOperation.Pop, 3),
            Op(CilOperation.Call, 2), Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        var typed = _typer.Type(scan, new(0, [new(4, 1, 4)], []), Format("{0}"), Declared(4, null));

        Assert.Null(typed.BoxOf[0]);
    }

    [Fact]
    public void AReferenceWrittenByItsToStringHasItsOwnHole()
    {
        var plain = Type(Op(CilOperation.NewObject, 1), Plain);
        var rich = Type(Op(CilOperation.NewObject, 1), Rich);
        var nothing = Type(Null(1), null);
        var number = Type(Op(CilOperation.NewObject, 1), Int);

        Assert.Equal(Plain, plain.Types[0]);
        Assert.Equal(AnyReference, rich.Types[0]);
        Assert.Equal("primitive:string", nothing.Types[0].CanonicalName);
        Assert.Equal(AnyReference, number.Types[0]);
        Assert.Equal(["ToStringHole`1", "FormattedHole`1", "ToStringHole`1", "FormattedHole`1"],
            _types.Asked.Select(name => name[(name.LastIndexOf('.') + 1)..]));
    }

    [Fact]
    public void AnArgumentNoHoleNamesCarriesNoFormatting()
    {
        var scan = Scan([2], Text("x", 0), Box(Int, 1), Op(CilOperation.Call, 2), Op(CilOperation.Pop, 1),
            Op(CilOperation.Return, 0));

        var typed = _typer.Type(scan, new(0, [new(2, 1, 2)], []), Format("x"),
            new Lazy<ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>>(
                () => throw new InvalidOperationException("A boxed value needs no static types.")));

        Assert.Equal("System.Text.UnnamedHole`1", _types.Asked[^1]);
        Assert.Equal(typed.Types.Length, typed.Holes.Length);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("toStringOnly", Missing(() => new CompositeFormatArgumentTyper(null!, new Nullables(), _types)));
        Assert.Equal("nullables", Missing(() => new CompositeFormatArgumentTyper(new ToStringOnly(), null!, _types)));
        Assert.Equal("types", Missing(() => new CompositeFormatArgumentTyper(new ToStringOnly(), new Nullables(), null!)));

        static string? Missing(Func<object> construct) => Assert.Throws<ArgumentNullException>(construct).ParamName;
    }

    // One argument pushed by the instruction, with the static type the analysis declares for it.
    private CompositeFormatArguments Type(
        (CilOperation, CilOperand, int) argument, CliTypeIdentity? declared, uint item = 0, uint otherThanHex = 0)
    {
        var scan = Scan([2], Text("{0}", 0), argument, Op(CilOperation.Call, 2), Op(CilOperation.Pop, 1),
            Op(CilOperation.Return, 0));
        return _typer.Type(scan, new(0, [new(2, 1, 2)], []), Format("{0}", item, otherThanHex), Declared(2, declared));
    }

    private static ConstantFormat Format(string format, uint item = 0, uint otherThanHex = 0)
    {
        Assert.True(CompositeFormatParser.TryParse(format, out _, out _, out _, out var encoded));
        return new(0, encoded!, item, otherThanHex);
    }

    private static Lazy<ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>> Declared(int call, CliTypeIdentity? type) =>
        new(() => ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty.Add(call, [null, type]));

    private sealed class ToStringOnly : IToStringOnlyTypeClassifier
    {
        public bool IsToStringOnly(CliTypeIdentity type) =>
            type.Equals(Plain) || type.CanonicalName == "primitive:string";
    }

    private sealed class Nullables : INullableTypeResolver
    {
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => type.Equals(Maybe) ? Int : null;
    }
}
