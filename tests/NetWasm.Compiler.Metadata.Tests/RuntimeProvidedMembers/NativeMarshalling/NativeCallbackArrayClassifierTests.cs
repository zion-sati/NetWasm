// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// An array native code passes to a delegate is a managed copy of the size its declaration gives.
public sealed class NativeCallbackArrayClassifierTests
{
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly string[] Count = ["LoadLocal 0", "LoadArrayLength", "ConvertInt32"];

    [Fact]
    public void ABlittableArrayIsCopiedInAndOnlyOutWithOut()
    {
        var streams = Classify(Int32);
        var both = Classify(Int32, NativeParameterFlow.In | NativeParameterFlow.Out);

        Assert.Equal(["LoadNull", "StoreLocal 0", "LoadArgument 0", "BranchIfFalse L0", "LoadInt32 1", "NewArray primitive:i4", "StoreLocal 0",
            "LoadLocal 0", "LoadArgument 0", .. Count, "ConvertArrayContentsToManaged<i4, BlittableArrayMarshaler`1<i4>>", "L0:"],
            ConversionStubs.Lines(streams, streams.Marshal));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams, streams.Load));
        Assert.Empty(streams.Unmarshal);
        Assert.Empty(streams.Cleanup);
        Assert.Equal(["LoadLocal 0", "BranchIfFalse L0", "LoadLocal 0", "LoadArgument 0", .. Count,
            "ConvertArrayContentsToUnmanaged<i4, BlittableArrayMarshaler`1<i4>>", "L0:"], ConversionStubs.Lines(both, both.Unmarshal));
    }

    [Fact]
    public void AnOutArrayStartsEmpty()
    {
        var streams = Classify(Int32, NativeParameterFlow.Out);

        Assert.DoesNotContain(ConversionStubs.Lines(streams, streams.Marshal), line => line.StartsWith("Convert", StringComparison.Ordinal));
        Assert.NotEmpty(streams.Unmarshal);
    }

    // The strings the array brought in are freed before the ones it leaves replace them; an out array brought none.
    [Theory]
    [InlineData(NativeParameterFlow.In | NativeParameterFlow.Out, true)]
    [InlineData(NativeParameterFlow.Out, false)]
    public void TheStringsAReplacedArrayHeldAreFreed(NativeParameterFlow flow, bool freed)
    {
        var streams = Classify(String, flow);

        string[] free = freed ? ["LoadArgument 0", .. Count, "FreeArrayContents<string, LPSTRArrayElementMarshaler>"] : [];
        Assert.Equal(["LoadLocal 0", "BranchIfFalse L0", .. free, "LoadLocal 0", "LoadArgument 0", .. Count,
            "ConvertArrayContentsToUnmanaged<string, LPSTRArrayElementMarshaler>", "L0:"], ConversionStubs.Lines(streams, streams.Unmarshal));
    }

    [Theory]
    [InlineData("bool", UnmanagedType.U1, false, "bool, BoolMarshaler`1<u1>")]
    [InlineData("char", null, false, "char, AnsiCharArrayMarshaler")]
    [InlineData("char", null, true, "char, BlittableArrayMarshaler`1<char>")]
    [InlineData("string", null, true, "string, LPWSTRMarshaler")]
    public void AnElementConvertsAsItsSubtypeAndCharSetSay(string element, UnmanagedType? subtype, bool unicode, string arguments)
    {
        var type = element switch { "bool" => Bool, "char" => Char, _ => String };

        var streams = Classify(type, subtype: subtype, attributes: unicode ? MethodImportAttributes.CharSetUnicode : default);

        Assert.Contains($"ConvertArrayContentsToManaged<{arguments}>", ConversionStubs.Lines(streams, streams.Marshal));
    }

    // SizeConst and the size parameter add up, after the callback's leading argument; a size that is no int32 throws.
    [Fact]
    public void ItsSizeIsTheConstantPlusTheParameter()
    {
        Assert.Equal(["LoadInt32 7"], Size(new(7, null), Int32));
        Assert.Equal(["LoadArgument 2", "ConvertNumeric"], Size(new(0, 1), Int32));
        Assert.Equal(["LoadArgument 2", "ConvertNumeric", "LoadInt32 7", "AddChecked"], Size(new(7, 1), Int32));
        Assert.Equal(["LoadArgument 2", "LoadObject primitive:i4", "ConvertNumeric"], Size(new(0, 1), CliTypeIdentity.ManagedByReference(Int32)));
    }

    [Theory]
    [InlineData("i1", false)]
    [InlineData("i2", false)]
    [InlineData("i8", false)]
    [InlineData("nativeint", false)]
    [InlineData("u1", true)]
    [InlineData("u2", true)]
    [InlineData("u4", true)]
    [InlineData("u8", true)]
    [InlineData("nativeuint", true)]
    public void ItsSizeIsCheckedAsTheParametersTypeIsSigned(string type, bool isUnsigned)
    {
        var streams = Classify(Int32, size: new(0, 1), sizeType: CliTypeIdentity.Primitive(type, CliValueKind.I4));

        var conversion = streams.Marshal.OfType<CilBodyElement.Instruction>().Select(element => element.Operand)
            .OfType<CilOperand.NumericConversion>().Single();
        Assert.Equal(new CilOperand.NumericConversion(32, false, true, isUnsigned, false), conversion);
    }

    [Fact]
    public void AnArrayOfStructsConvertsElementByElement()
    {
        var source = new NativeStructSource();
        var named = source.Add("Named", [("Name", String, null), ("Flag", Bool, null)]);

        var both = Classify(named, NativeParameterFlow.In | NativeParameterFlow.Out, source);
        var isOut = Classify(named, NativeParameterFlow.Out, source);
        var isIn = Classify(named, NativeParameterFlow.None, source);

        Assert.Equal(["LoadArgument 0", "StoreLocal 1", "LoadNull", "StoreLocal 0"], ConversionStubs.Lines(both, both.Marshal)[..4]);
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(both, both.Load));
        Assert.Contains("PtrToStringUTF8", ConversionStubs.Lines(both, both.Marshal));
        Assert.DoesNotContain("PtrToStringUTF8", ConversionStubs.Lines(isOut, isOut.Marshal));
        Assert.Contains("FreeCoTaskMem", ConversionStubs.Lines(both, both.Unmarshal));
        Assert.DoesNotContain("FreeCoTaskMem", ConversionStubs.Lines(isOut, isOut.Unmarshal));
        Assert.Contains("StringToCoTaskMemUTF8", ConversionStubs.Lines(isOut, isOut.Unmarshal));
        Assert.Empty(isIn.Unmarshal);
    }

    [Fact]
    public void WhatDesktopRejectsFailsTheBuild()
    {
        var source = new NativeStructSource();
        var auto = source.Add("Auto", [("Flag", Bool, null)], CliTypeLayoutKind.Auto);

        AssertUnsupported("LPArray", () => Classify(Int32, marshalAs: UnmanagedType.I4));
        AssertUnsupported("ArraySubType", () => Classify(Bool, subtype: UnmanagedType.R8));
        AssertUnsupported("elements", () => Classify(auto, source: source));
        AssertUnsupported("elements", () => Classify(CliTypeIdentity.SzArray(Int32)));
        AssertUnsupported("SizeParamIndex", () => Classify(Int32, size: new(0, 2)));
        AssertUnsupported("integer", () => Classify(Int32, size: new(0, 1), sizeType: Bool));

        static void AssertUnsupported(string message, Action classify)
        {
            var diagnostic = Assert.Throws<CompilerException>(classify).Diagnostic;
            Assert.Equal(DiagnosticCode.NativeInterop, diagnostic.Code);
            Assert.Contains(message, diagnostic.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var members = ConversionStubs.Members();
        var blittable = new Blittable();
        var arrays = ConversionStubs.Arrays();
        var copiers = new NativeStructCopierFactory(new NativeStructLayoutPlannerFactory().Create(new NativeStructSource()));
        var classifier = new NativeCallbackArrayClassifier(members, blittable, arrays, copiers);
        var invoke = new MethodSignatureModel(Void, [CliTypeIdentity.SzArray(Int32)]);

        Assert.Throws<ArgumentNullException>("members", () => new NativeCallbackArrayClassifier(null!, blittable, arrays, copiers));
        Assert.Throws<ArgumentNullException>("blittable", () => new NativeCallbackArrayClassifier(members, null!, arrays, copiers));
        Assert.Throws<ArgumentNullException>("arrays", () => new NativeCallbackArrayClassifier(members, blittable, null!, copiers));
        Assert.Throws<ArgumentNullException>("copiers", () => new NativeCallbackArrayClassifier(members, blittable, arrays, null!));
        Assert.Throws<ArgumentNullException>("invoke", () => classifier.Classify(0, 0, null!, Declaration(default), "m"));
        Assert.Throws<ArgumentNullException>("declaration", () => classifier.Classify(0, 0, invoke, null!, "m"));
    }

    private static string[] Size(NativeArraySize size, CliTypeIdentity sizeType)
    {
        var streams = Classify(Int32, size: size, sizeType: sizeType, leading: 1);
        var lines = ConversionStubs.Lines(streams, streams.Marshal);
        return lines[4..Array.IndexOf(lines, "NewArray primitive:i4")];
    }

    private static NativeArgumentStreams Classify(CliTypeIdentity element, NativeParameterFlow flow = NativeParameterFlow.None,
        NativeStructSource? source = null, UnmanagedType? marshalAs = UnmanagedType.LPArray, UnmanagedType? subtype = null,
        MethodImportAttributes attributes = default, NativeArraySize? size = null, CliTypeIdentity? sizeType = null, int leading = 0)
    {
        var declaration = Declaration(attributes) with
        {
            ParameterFlows = new([flow, NativeParameterFlow.None]),
            MarshalAs = new(null, [marshalAs, null]) { ArrayElements = [subtype, null], ArraySizes = [size ?? NativeArraySize.Unspecified] },
        };
        return new NativeCallbackArrayClassifier(ConversionStubs.Members(), new Blittable(), ConversionStubs.Arrays(),
                new NativeStructCopierFactory(new NativeStructLayoutPlannerFactory().Create(source ?? new NativeStructSource())))
            .Classify(0, leading, new(Void, [CliTypeIdentity.SzArray(element), sizeType ?? Int32]), declaration, "Callee");
    }

    private static NativeImportDeclaration Declaration(MethodImportAttributes attributes) =>
        new(string.Empty, string.Empty, attributes, IsVarArg: false, HasMarshalling: false, null);

    private sealed class Blittable : INativeBlittableTypeClassifier
    {
        public bool IsBlittable(CliTypeIdentity type) => type.Equals(Int32);
    }
}
