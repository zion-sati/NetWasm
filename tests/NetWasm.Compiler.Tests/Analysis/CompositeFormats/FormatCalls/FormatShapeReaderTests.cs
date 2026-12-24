// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;

public sealed class FormatShapeReaderTests
{
    private static readonly CliTypeIdentity Text = FormatMethods.Text;
    private static readonly CliTypeIdentity Object = FormatMethods.Object;
    private static readonly CliTypeIdentity Provider = FormatMethods.Provider;

    [Fact]
    public void ReadsHowManyObjectsFollowTheFormat()
    {
        Assert.Equal(new CompositeFormatCall(1, Provider: false), Read(Text, Object));
        Assert.Equal(new CompositeFormatCall(3, Provider: false), Read(Text, Object, Object, Object));
        Assert.Equal(new CompositeFormatCall(2, Provider: true), Read(Provider, Text, Object, Object));
        Assert.Equal(new CompositeFormatCall(0, Provider: false, Params: true), Read(Text, FormatMethods.Objects));
        Assert.Equal(new CompositeFormatCall(0, Provider: true, Params: true), Read(Provider, Text, FormatMethods.Objects));
        Assert.Equal((2, 4, 3), (new CompositeFormatCall(1, false).Parameters, new CompositeFormatCall(2, true).Parameters,
            new CompositeFormatCall(0, true, Params: true).Parameters));
    }

    [Fact]
    public void ReadsABuildersAppendFormat()
    {
        var append = Append(FormatMethods.Builder, FormatMethods.Builder);

        Assert.Equal(new CompositeFormatCall(1, Provider: false, Builder: true), new FormatShapeReader().Read(append));
        Assert.Null(new FormatShapeReader().Read(append with { Definition = append.Definition with { Name = "Append" } }));
        Assert.Null(new FormatShapeReader().Read(Append(FormatMethods.Resources, FormatMethods.Builder)));
        Assert.Null(new FormatShapeReader().Read(Append(FormatMethods.Builder, Text)));
    }

    [Fact]
    public void AnyOtherSignatureIsNone()
    {
        Assert.Null(Read(Text));
        Assert.Null(Read(Provider, Text));
        Assert.Null(Read(Object, Object));
        Assert.Null(Read(Provider, Object, Object));
        Assert.Null(Read(Text, Object, Object, Object, Object));
        Assert.Null(Read(Text, Object, Text));
        Assert.Null(Read(Text, CliTypeIdentity.SzArray(Text)));
        Assert.Null(Read(Text, CliTypeIdentity.Array(Object, 2)));
        Assert.Null(Read(Text, Object, FormatMethods.Objects));
    }

    [Fact]
    public void AVirtualGenericOrInstanceMethodIsNone()
    {
        var method = FormatMethods.Method("Format", FormatMethods.Resources, Text, Object);
        MethodInstanceModel[] others =
        [
            method with { Definition = method.Definition with { IsVirtual = true } },
            method with { Definition = method.Definition with { GenericArity = 1 } },
            method with { Definition = method.Definition with { IsStatic = false } },
            method with { DeclaringType = CliTypeIdentity.GenericInstantiation(FormatMethods.Resources, [Object]) },
            method with { Definition = method.Definition with { Signature = new(Object, method.Definition.Signature.ParameterSignatureTypes) } },
        ];
        foreach (var other in others) Assert.Null(new FormatShapeReader().Read(other));
        Assert.Throws<ArgumentNullException>(() => new FormatShapeReader().Read(null!));
    }

    private static CompositeFormatCall? Read(params CliTypeIdentity[] parameters) =>
        new FormatShapeReader().Read(FormatMethods.Method("Format", FormatMethods.Resources, parameters));

    private static MethodInstanceModel Append(CliTypeIdentity owner, CliTypeIdentity returns)
    {
        var method = FormatMethods.Method("AppendFormat", owner, Text, Object);
        return method with { Definition = method.Definition with { IsStatic = false, Signature = new(returns, method.Signature.ParameterSignatureTypes) } };
    }
}
