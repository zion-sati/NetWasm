// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatCallWriterTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Str =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    private readonly Resolvers _resolvers = new();
    private readonly CompositeFormatCallWriter _writer;
    private readonly ImmutableArray<CilInstruction>.Builder _instructions;

    public CompositeFormatCallWriterTests()
    {
        _writer = new(_resolvers, _resolvers, _resolvers);
        _instructions = Scan([3], Text("{0}{1}", 0), Box(Int, 1), Box(Int, 2), Op(CilOperation.Call, 3),
            Op(CilOperation.Return, 1)).Body.Instructions.ToBuilder();
    }

    private static CompositeFormatSources Sources => new(0, [new(3, 1, 3), new(3, 2, 3)], []);

    private static ConstantFormat Format => new(0, "encoded", 0, 0);

    private static CompositeFormatArguments Arguments => new([Int, Int], [Int, Int], [1, 2]);

    private void Write(CompositeFormatSources sources, CompositeFormatArguments arguments, CliTypeIdentity[]? texts) =>
        _writer.Write(_instructions, 3, new(2, false), sources, Format, arguments, texts);

    [Fact]
    public void TheTypedFormTakesTheValuesAsTheyWereBeforeBoxing()
    {
        Write(Sources with { Removed = [4] }, Arguments, null);

        Assert.Equal(new CilOperand.UserString("encoded"), _instructions[0].Operand);
        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.Call, CilOperation.Nop],
            _instructions.Skip(1).Select(instruction => instruction.Operation));
        Assert.Same(_resolvers.Typed, ((CilOperand.MethodInstance)_instructions[3].Operand).Value);
        Assert.Equal((new CompositeFormatCall(2, false), 4), _resolvers.Asked);
    }

    [Fact]
    public void TheStringPathWritesEachBoxedIntegerAsTextAndKeepsOtherBoxes()
    {
        var kept = _instructions[2];

        Write(Sources, Arguments, [Str, AnyReference]);

        Assert.Same(_resolvers.Text, ((CilOperand.MethodInstance)_instructions[1].Operand).Value);
        Assert.Equal(kept, _instructions[2]);
        Assert.Same(_resolvers.Strings, ((CilOperand.MethodInstance)_instructions[3].Operand).Value);
    }

    [Fact]
    public void AnArgumentThatWasNeverBoxedIsNotTouched()
    {
        var first = _instructions[1];

        Write(Sources, Arguments with { BoxOf = [null, null] }, [Str, Str]);

        Assert.Equal(first, _instructions[1]);
    }

    [Theory]
    [InlineData("stringFormats")]
    [InlineData("integerTexts")]
    [InlineData("typedFormats")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new CompositeFormatCallWriter(
            missing == "stringFormats" ? null! : _resolvers,
            missing == "integerTexts" ? null! : _resolvers,
            missing == "typedFormats" ? null! : _resolvers)).ParamName);

    private sealed class Resolvers : IStringFormatResolver, IIntegerTextResolver, ITypedFormatResolver
    {
        public MethodInstanceModel Strings { get; } = Instance(1);
        public MethodInstanceModel Text { get; } = Instance(2);
        public MethodInstanceModel Typed { get; } = Instance(3);
        public (CompositeFormatCall Call, int Types) Asked { get; private set; }

        MethodInstanceModel IStringFormatResolver.Resolve(CliTypeIdentity[] typeArguments) => Strings;

        MethodInstanceModel IIntegerTextResolver.Resolve(CliTypeIdentity integer) => Text;

        MethodInstanceModel ITypedFormatResolver.Resolve(
            CompositeFormatCall call, ImmutableArray<CliTypeIdentity> typeArguments)
        {
            Asked = (call, typeArguments.Length);
            return Typed;
        }

        private static MethodInstanceModel Instance(int token) => ImportFixtures.Instance(
            ImportFixtures.Method(token, "Helper", MethodSignatureModel.Create(CliValueKind.Void)));
    }
}
