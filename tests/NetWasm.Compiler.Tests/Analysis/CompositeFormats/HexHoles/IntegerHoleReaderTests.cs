// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

public sealed class IntegerHoleReaderTests
{
    private static readonly CliTypeIdentity Int = HandlerCode.Int;
    private static readonly CliTypeIdentity Text = HandlerCode.Text;
    private static readonly CliTypeIdentity Value = CliTypeIdentity.GenericParameter(method: true, 0);

    [Fact]
    public void ReadsAnIntegersHoleOfEitherHandler()
    {
        foreach (var handler in new[] { HandlerCode.DefaultHandler, HandlerCode.BuilderHandler })
        {
            var plain = Hole(handler, [Int], Value, Text);
            var aligned = Hole(handler, [Int], Value, Int, Text);
            Assert.Equal(new IntegerHole(plain, 2), Read(plain));
            Assert.Equal(new IntegerHole(aligned, 3), Read(aligned));
        }
    }

    [Fact]
    public void AnyOtherCallIsNoHole()
    {
        var handler = HandlerCode.DefaultHandler;
        MethodInstanceModel[] others =
        [
            HandlerCode.Method("AppendLiteral", handler, [Int], parameters: [Value, Text]),
            HandlerCode.Method("AppendFormatted", handler, parameters: [Text, Text]),
            HandlerCode.Method("AppendFormatted", handler, [Int], isStatic: true, parameters: [Value, Text]),
            HandlerCode.Method("AppendFormatted", handler, [], arity: 1, parameters: [Value, Text]),
            Hole(HandlerCode.Builder, [Int], Value, Text),
            Hole(CliTypeIdentity.SzArray(Int), [Int], Value, Text),
            Hole(handler, [Text], Value, Text),
            Hole(handler, [Int], Value),
            Hole(handler, [Int], Value, Int),
            Hole(handler, [Int], Value, Text, Text),
            Hole(handler, [Int], Value, Int, Int),
        ];
        foreach (var other in others) Assert.Null(Read(other));
    }

    [Fact]
    public void AnyOtherInstructionIsNoHole()
    {
        Assert.Null(new IntegerHoleReader().Read(new(0, 1, CilOperation.LoadNull, new CilOperand.None())));
        Assert.Null(new IntegerHoleReader().Read(new(0, 1, CilOperation.Call, new CilOperand.None())));
        Assert.Throws<ArgumentNullException>(() => new IntegerHoleReader().Read(null!));
    }

    private static MethodInstanceModel Hole(CliTypeIdentity handler, CliTypeIdentity[] arguments, params CliTypeIdentity[] parameters) =>
        HandlerCode.Method("AppendFormatted", handler, arguments, parameters: parameters);

    private static IntegerHole? Read(MethodInstanceModel method) =>
        new IntegerHoleReader().Read(new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(method)));
}
