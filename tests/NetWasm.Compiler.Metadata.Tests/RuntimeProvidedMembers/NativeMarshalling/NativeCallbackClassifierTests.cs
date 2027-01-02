// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.NativeStubs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// A delegate type's native callback converts what native code passes into what Invoke takes, and Invoke's result back.
public sealed class NativeCallbackClassifierTests
{
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    [Fact]
    public void AValueThatNeedsNoConversionPassesAsItIs()
    {
        var streams = Classify(Int32, [Int32, CliTypeIdentity.ManagedByReference(Int32)]);

        Assert.Equal([["LoadArgument 0"], ["LoadArgument 1"]], streams.Arguments.Select(argument => ConversionStubs.Lines(argument, argument.Load)));
        Assert.All(streams.Arguments, argument => Assert.Empty((string[])[.. ConversionStubs.Lines(argument, argument.Marshal), .. ConversionStubs.Lines(argument, argument.Unmarshal)]));
        Assert.Equal(["StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Load));
    }

    [Fact]
    public void ABoolIsTrueWhenItIsNotZeroAndReturnsAsOneOrZero()
    {
        var streams = Classify(Bool, [Bool]);

        Assert.Equal(["LoadArgument 0", "LoadInt32 0", "CompareGreaterThanUnsigned"], Load(streams));
        Assert.Equal(["LoadInt32 0", "CompareGreaterThanUnsigned", "StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Load));
    }

    [Fact]
    public void AnAnsiCharConvertsWithTheDeclarationsSettings()
    {
        var streams = Classify(Char, [Char], attributes: MethodImportAttributes.BestFitMappingDisable | MethodImportAttributes.ThrowOnUnmappableCharEnable);

        Assert.Equal(["LoadArgument 0", "ConvertToManaged"], Load(streams));
        Assert.Equal(["LoadInt32 0", "LoadInt32 1", "ConvertToNative", "StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
    }

    [Fact]
    public void AUtf16CharPassesAsItIs()
    {
        var streams = Classify(Char, [Char], attributes: MethodImportAttributes.CharSetUnicode);

        Assert.Equal(["LoadArgument 0"], Load(streams));
        Assert.Equal(["StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
    }

    [Theory]
    [InlineData(NativeParameterFlow.None, true, true)]
    [InlineData(NativeParameterFlow.In, true, false)]
    [InlineData(NativeParameterFlow.Out, false, true)]
    public void AByReferenceBoolIsAManagedCopyThatGoesTheWaysItsFlowSays(NativeParameterFlow flow, bool isIn, bool isOut)
    {
        var streams = Classify(Void, [CliTypeIdentity.ManagedByReference(Bool)], flows: [flow]);

        var argument = streams.Arguments.Single();
        Assert.Equal(isIn
            ? ["LoadArgument 0", "LoadObject primitive:i4", "LoadInt32 0", "CompareGreaterThanUnsigned", "StoreLocal 0"]
            : ["LoadInt32 0", "StoreLocal 0"], ConversionStubs.Lines(argument, argument.Marshal));
        Assert.Equal(["LoadLocalAddress 0"], Load(streams));
        Assert.Equal(isOut ? ["LoadArgument 0", "LoadLocal 0", "LoadInt32 0", "CompareGreaterThanUnsigned", "StoreObject primitive:i4"] : [],
            ConversionStubs.Lines(argument, argument.Unmarshal));
        Assert.Empty(streams.Result.Locals);
    }

    // Native code keeps the text it passes, and frees the text it gets.
    [Theory]
    [InlineData(null, "PtrToStringUTF8", "StringToCoTaskMemUTF8")]
    [InlineData(UnmanagedType.LPWStr, "PtrToStringUni", "StringToCoTaskMemUni")]
    public void AStringIsReadFromNativeMemoryAndReturnedInNewMemory(UnmanagedType? marshalAs, string toManaged, string toNative)
    {
        var streams = Classify(String, [String], marshalAs: marshalAs);

        Assert.Equal(["LoadArgument 0", toManaged], Load(streams));
        Assert.Empty(streams.Arguments.Single().Cleanup);
        Assert.Equal([toNative, "StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Load));
    }

    // The text a pointer names is read in and freed when the string that comes out replaces it.
    [Theory]
    [InlineData(NativeParameterFlow.None, null, true, true)]
    [InlineData(NativeParameterFlow.In, null, true, false)]
    [InlineData(NativeParameterFlow.Out, UnmanagedType.LPWStr, false, true)]
    [InlineData(NativeParameterFlow.In | NativeParameterFlow.Out, UnmanagedType.LPWStr, true, true)]
    public void AByReferenceStringGoesTheWaysItsFlowSays(NativeParameterFlow flow, UnmanagedType? marshalAs, bool isIn, bool isOut)
    {
        var pointer = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt).CanonicalName;
        var (toManaged, toNative) = marshalAs is null ? ("PtrToStringUTF8", "StringToCoTaskMemUTF8") : ("PtrToStringUni", "StringToCoTaskMemUni");

        var streams = Classify(Void, [CliTypeIdentity.ManagedByReference(String)], flows: [flow], marshalAs: marshalAs);

        var argument = streams.Arguments.Single();
        Assert.Equal(isIn ? ["LoadArgument 0", $"LoadObject {pointer}", toManaged, "StoreLocal 0"] : ["LoadNull", "StoreLocal 0"],
            ConversionStubs.Lines(argument, argument.Marshal));
        Assert.Equal(["LoadLocalAddress 0"], Load(streams));
        string[] free = isIn ? ["LoadArgument 0", $"LoadObject {pointer}", "FreeCoTaskMem"] : [];
        Assert.Equal(isOut ? [.. free, "LoadArgument 0", "LoadLocal 0", toNative, $"StoreObject {pointer}"] : [],
            ConversionStubs.Lines(argument, argument.Unmarshal));
    }

    // A struct result's leading pointer moves an array argument up one, as every other.
    [Fact]
    public void AnArrayIsItsOwnClassifiers()
    {
        var source = new NativeStructSource();
        var flagged = source.Add("Flagged", fields: [("A", Int32, null), ("B", Bool, null)]);
        var arrays = new RecordingArrays();

        var streams = Classify(flagged, [Int32, CliTypeIdentity.SzArray(Int32)], source, arrays: arrays);

        Assert.Equal((1, 1), arrays.Position);
        Assert.Same(arrays.Streams, streams.Arguments[1]);
    }

    // A pointer native code passes becomes a delegate, and a delegate the callback returns a pointer.
    [Fact]
    public void ADelegateConvertsBothWays()
    {
        var delegates = new NamedDelegateTypes();
        var callee = delegates.Add("Callee");

        var streams = Classify(callee, [callee], delegates: delegates);

        var argument = streams.Arguments.Single();
        Assert.Contains("GetDelegateForFunctionPointer<Callee>", ConversionStubs.Lines(argument, argument.Marshal));
        Assert.Equal(["LoadLocal 0"], Load(streams));
        Assert.Contains("GetFunctionPointerForDelegate<Callee>", ConversionStubs.Lines(streams.Result, streams.Result.Store));
        Assert.Equal(["LoadLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Load));
    }

    [Theory]
    [InlineData(NativeParameterFlow.None, true, true)]
    [InlineData(NativeParameterFlow.In, true, false)]
    [InlineData(NativeParameterFlow.Out, false, true)]
    public void AByReferenceDelegateGoesTheWaysItsFlowSays(NativeParameterFlow flow, bool isIn, bool isOut)
    {
        var delegates = new NamedDelegateTypes();
        var callee = delegates.Add("Callee");

        var streams = Classify(Void, [CliTypeIdentity.ManagedByReference(callee)], flows: [flow], delegates: delegates);

        var argument = streams.Arguments.Single();
        Assert.Equal(["LoadLocalAddress 1"], Load(streams));
        Assert.Equal(isIn, ConversionStubs.Lines(argument, argument.Marshal).Contains("GetDelegateForFunctionPointer<Callee>"));
        Assert.Equal(isOut, ConversionStubs.Lines(argument, argument.Unmarshal).Contains("GetFunctionPointerForDelegate<Callee>"));
    }

    // Two fields pass by address: the copy native code made is read into a managed value, and a result is written where
    // native code's leading pointer says, which moves the arguments up one.
    [Fact]
    public void AStructPassesThroughItsNativeCopysAddress()
    {
        var source = new NativeStructSource();
        var flagged = source.Add("Flagged", fields: [("A", Int32, null), ("B", Bool, null)]);

        var streams = Classify(flagged, [flagged], source);

        var argument = streams.Arguments.Single();
        Assert.Equal(["LoadArgument 1", "StoreLocal 0"], ConversionStubs.Lines(argument, argument.Marshal)[..2]);
        Assert.Equal(["LoadLocal 1"], Load(streams));
        Assert.Empty(argument.Unmarshal);
        Assert.Equal(["LoadArgument 0", "StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Prepare));
        Assert.Equal("StoreLocal 1", ConversionStubs.Lines(streams.Result, streams.Result.Store)[0]);
        Assert.Empty(streams.Result.Load);
    }

    [Fact]
    public void AStructOfOneFieldPassesAsItsScalar()
    {
        var source = new NativeStructSource();
        var flag = source.Add("Flag", fields: [("B", Bool, null)]);

        var streams = Classify(flag, [flag], source);

        var argument = streams.Arguments.Single();
        Assert.Contains("StoreObject primitive:i4", ConversionStubs.Lines(argument, argument.Marshal));
        Assert.Contains("LocalAllocate", ConversionStubs.Lines(argument, argument.Marshal));
        Assert.Contains("LocalAllocate", ConversionStubs.Lines(streams.Result, streams.Result.Prepare));
        Assert.Equal(["LoadLocal 0", "LoadObject primitive:i4"], ConversionStubs.Lines(streams.Result, streams.Result.Load));
    }

    [Theory]
    [InlineData(NativeParameterFlow.None, true, true)]
    [InlineData(NativeParameterFlow.In, true, false)]
    [InlineData(NativeParameterFlow.Out, false, true)]
    public void AByReferenceStructIsAManagedCopyThatGoesTheWaysItsFlowSays(NativeParameterFlow flow, bool isIn, bool isOut)
    {
        var source = new NativeStructSource();
        var flagged = source.Add("Flagged", fields: [("A", Int32, null), ("B", Bool, null)]);

        var streams = Classify(Void, [CliTypeIdentity.ManagedByReference(flagged)], source, flows: [flow]);

        var argument = streams.Arguments.Single();
        Assert.Equal(["LoadLocalAddress 1"], Load(streams));
        Assert.Equal(isIn, ConversionStubs.Lines(argument, argument.Marshal).Contains("CompareGreaterThanUnsigned"));
        Assert.Equal(isOut, ConversionStubs.Lines(argument, argument.Unmarshal).Contains("CompareGreaterThanUnsigned"));
    }

    // The caller's strings stay the caller's, but for the ones a ref struct brings in and Invoke may have replaced.
    [Theory]
    [InlineData(NativeParameterFlow.None, 1)]
    [InlineData(NativeParameterFlow.In, 0)]
    [InlineData(NativeParameterFlow.Out, 0)]
    public void TheStringsAReplacedStructHeldAreFreed(NativeParameterFlow flow, int freed)
    {
        var source = new NativeStructSource();
        var named = source.Add("Named", fields: [("Name", String, null), ("Padded", String, null)]);

        var argument = Classify(Void, [CliTypeIdentity.ManagedByReference(named)], source, flows: [flow]).Arguments.Single();
        var byValue = Classify(Void, [named], source).Arguments.Single();

        // Two strings, for each pointer size.
        Assert.Equal(4 * freed, ConversionStubs.Lines(argument, argument.Unmarshal).Count(line => line == "FreeCoTaskMem"));
        Assert.Empty(byValue.Unmarshal);
        Assert.Empty(byValue.Cleanup);
    }

    [Fact]
    public void WithoutRuntimeMarshallingEveryValuePassesAsItIs()
    {
        var streams = Classify(Bool, [Char], disabled: true);

        Assert.Equal(["LoadArgument 0"], Load(streams));
        Assert.Equal(["StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMarshalAsThePositionCannotTakeFailsTheBuild(bool text)
    {
        var type = text ? String : Bool;

        var parameter = Assert.Throws<CompilerException>(() => Classify(Void, [type], marshalAs: UnmanagedType.R8));
        var result = Assert.Throws<CompilerException>(() => Classify(type, [], marshalAs: UnmanagedType.R8));

        Assert.All([parameter, result], error => Assert.Equal(DiagnosticCode.NativeInterop, error.Diagnostic.Code));
    }

    // The planner that gave the declaration a native copy and the factory that copies it read the same struct.
    [Fact]
    public void APlannedNativeCopyWithoutACopierIsACompilerError()
    {
        var source = new NativeStructSource();
        var flagged = source.Add("Flagged", fields: [("A", Int32, null), ("B", Bool, null)]);

        var error = Assert.Throws<CompilerException>(() => Classify(Void, [flagged], source, copiers: new NoCopiers()));

        Assert.Equal(DiagnosticCode.CompilerInvariant, error.Diagnostic.Code);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var classifier = new NativeCallbackClassifier(ConversionStubs.Members(), new NoCopiers(), new NamedDelegateTypes(), new RecordingArrays());
        var signature = new MethodSignatureModel(Void, []);
        var native = new NativeFunctionPointerCall(signature, Declaration(0));

        Assert.Throws<ArgumentNullException>("members", () => new NativeCallbackClassifier(null!, new NoCopiers(), new NamedDelegateTypes(), new RecordingArrays()));
        Assert.Throws<ArgumentNullException>("copiers", () => new NativeCallbackClassifier(ConversionStubs.Members(), null!, new NamedDelegateTypes(), new RecordingArrays()));
        Assert.Throws<ArgumentNullException>("delegates", () => new NativeCallbackClassifier(ConversionStubs.Members(), new NoCopiers(), null!, new RecordingArrays()));
        Assert.Throws<ArgumentNullException>("arrays", () => new NativeCallbackClassifier(ConversionStubs.Members(), new NoCopiers(), new NamedDelegateTypes(), null!));
        Assert.Throws<ArgumentNullException>("callback", () => classifier.Classify(null!, signature, native));
        Assert.Throws<ArgumentNullException>("invoke", () => classifier.Classify(Callback(false), null!, native));
        Assert.Throws<ArgumentNullException>("native", () => classifier.Classify(Callback(false), signature, null!));
    }

    private static string[] Load(NativeStubStreams streams) =>
        ConversionStubs.Lines(streams.Arguments.Single(), streams.Arguments.Single().Load);

    private static NativeStubStreams Classify(CliTypeIdentity result, CliTypeIdentity[] parameters, NativeStructSource? source = null,
        NativeParameterFlow[]? flows = null, UnmanagedType? marshalAs = null, MethodImportAttributes attributes = default,
        bool disabled = false, INativeStructCopierFactory? copiers = null, NamedDelegateTypes? delegates = null,
        RecordingArrays? arrays = null)
    {
        var layouts = new NativeStructLayoutPlannerFactory().Create(source ?? new NativeStructSource());
        var declaration = Declaration(attributes) with
        {
            ParameterFlows = new([.. flows ?? []]),
            MarshalAs = new(marshalAs, [.. parameters.Select(_ => marshalAs)]),
        };
        var invoke = new MethodSignatureModel(result, [.. parameters]);
        var native = new NativeMarshallingStubPlanner().Plan(invoke, declaration, layouts) ?? invoke;
        return new NativeCallbackClassifier(ConversionStubs.Members(), copiers ?? new NativeStructCopierFactory(layouts),
                delegates ?? new NamedDelegateTypes(), arrays ?? new RecordingArrays())
            .Classify(Callback(disabled), invoke, new(native, declaration));
    }

    private static NativeImportDeclaration Declaration(MethodImportAttributes attributes) =>
        new(string.Empty, string.Empty, attributes, IsVarArg: false, HasMarshalling: false, null);

    private static MethodInstanceModel Callback(bool disabled)
    {
        var assembly = new AssemblyIdentity("Program");
        var signature = new MethodSignatureModel(Void, []);
        return new(new(new(assembly, 0x06000003), new(assembly, 0x02000002), "<native>InvokeCallback", true, signature, 0)
        {
            DisablesRuntimeMarshalling = disabled,
        }, CliTypeIdentity.Named(assembly, "", "Callee", false), [], signature);
    }

    private sealed class RecordingArrays : INativeCallbackArrayClassifier
    {
        public NativeArgumentStreams Streams { get; } = new([], [], [], [], []);

        public (int Parameter, int Leading) Position { get; private set; }

        public NativeArgumentStreams Classify(int parameter, int leading, MethodSignatureModel invoke, NativeImportDeclaration declaration, string method)
        {
            Position = (parameter, leading);
            return Streams;
        }
    }

    private sealed class NoCopiers : INativeStructCopierFactory
    {
        public INativeStructCopier? Create(CliTypeIdentity type, NativeScalarConversions conversions) => null;
    }
}
