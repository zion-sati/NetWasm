// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeMarshallingClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("Native");

    // Only malformed metadata has a struct that contains itself; its array is refused as not blittable rather than
    // walked forever. The field's type carries a modifier, as one the reader keeps (a calling convention) would.
    [Fact]
    public void AStructThatContainsItselfIsNotBlittable()
    {
        var cyclic = CliTypeIdentity.Named(Assembly, "Native", "Cyclic", isValueType: true);
        var fieldKey = new EntityKey(Assembly, 0x04000001);
        var definition = new TypeDefinitionModel(new(Assembly, 0x02000002), "Native", "Cyclic", true, [fieldKey], [])
        {
            LayoutKind = CliTypeLayoutKind.Sequential,
        };
        var modifier = CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "CallConvCdecl", false);
        var field = new FieldDefinitionModel(fieldKey, definition.Key, "Self", CliValueKind.ValueType, false)
        {
            SignatureType = CliTypeIdentity.Modified(cyclic, modifier, false),
        };
        var classifier = NativeMarshallingClassifierFactory.Create(new Definitions(definition), new NoBases(), new FakeMethodRepository(),
            new NativeBlittableTypeClassifier(new Definitions(definition), new Fields(field)), ConversionStubs.Members(), ConversionStubs.Arrays(),
            ConversionStubs.StringBuilders(),
            new NativeStructCopierFactory(new NativeStructLayoutPlannerFactory().Create(
                new CompilationNativeStructSource(new Definitions(definition), new Fields(field)))), new NamedDelegateTypes(), new NamedDelegateTypes());
        var stubDefinition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Fill", true,
            new(CliValueKind.Void, [CliValueKind.ManagedReference]), 0);
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [CliTypeIdentity.SzArray(cyclic)]);
        var stub = new MethodInstanceModel(stubDefinition, CliTypeIdentity.Named(Assembly, "Native", "Holder", false), [], signature);

        var import = new NativeImportDeclaration("mule", "fill", default, IsVarArg: false, HasMarshalling: false, null);
        var exception = Assert.ThrowsAny<Exception>(() => classifier.Classify(stub, import, signature));

        Assert.Contains("elements must be blittable", exception.Message, StringComparison.Ordinal);
    }

    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Native", "Pair", isValueType: true);
    private static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Builder =
        CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Text", "StringBuilder", isValueType: false);
    private static readonly TypeDefinitionModel AutoLayout =
        new(new(Assembly, 0x02000003), "Native", "Pair", true, [], []) { LayoutKind = CliTypeLayoutKind.Auto };
    private static readonly NativeImportDeclaration Import = new("mule", "f", default, IsVarArg: false, HasMarshalling: false, null);

    // A struct result the native function writes through a leading pointer: the stub passes a zeroed native copy's
    // address first and converts the copy into the result after the call.
    [Fact]
    public void AStructResultThroughTheLeadingPointerConvertsFromAZeroedNativeCopy()
    {
        var copier = new RecordingCopier();
        var signature = new MethodSignatureModel(Pair, [Int32]);

        var streams = Classifier(copier).Classify(Stub(signature), Import, new MethodSignatureModel(Void, [NativeInt, Int32]));

        Assert.Equal([CilOperation.LoadLocal], streams.Result.Leading.Select(element =>
            ((CilBodyElement.LocalInstruction)element).Operation));
        Assert.Equal([NativeCopyDirection.ToManaged], copier.Directions);
        Assert.Equal([CilOperation.LoadArgument], streams.Arguments.Single().Load.Select(element =>
            ((CilBodyElement.Instruction)element).Operation));
    }

    // A struct by reference copies in only with [In], back only with [Out], and both ways with neither or both.
    [Theory]
    [InlineData(NativeParameterFlow.None, true, true)]
    [InlineData(NativeParameterFlow.In, true, false)]
    [InlineData(NativeParameterFlow.Out, false, true)]
    [InlineData(NativeParameterFlow.In | NativeParameterFlow.Out, true, true)]
    public void AStructByReferenceCopiesTheWaysItsFlowSays(NativeParameterFlow flow, bool copiesIn, bool copiesOut)
    {
        var copier = new RecordingCopier();
        var signature = new MethodSignatureModel(Void, [CliTypeIdentity.ManagedByReference(Pair)]);

        Classifier(copier).Classify(Stub(signature), Import with { ParameterFlows = new([flow]) },
            new MethodSignatureModel(Void, [NativeInt]));

        Assert.Equal((copiesIn, copiesOut), (copier.Directions.Contains(NativeCopyDirection.ToNative),
            copier.Directions.Contains(NativeCopyDirection.ToManaged)));
    }

    // Without runtime marshalling a bool or char keeps its own form, also a delegate's over a native function.
    [Fact]
    public void WithoutRuntimeMarshallingEveryValuePassesAsItIs()
    {
        var stub = Stub(new MethodSignatureModel(Bool, [Bool]));
        stub = stub with { Definition = stub.Definition with { DisablesRuntimeMarshalling = true } };

        var streams = Classifier(null).Classify(stub, Import, stub.Signature);

        Assert.Equal(["LoadArgument 0"], ConversionStubs.Lines(streams.Arguments.Single(), streams.Arguments.Single().Load));
        Assert.Equal(["StoreLocal 0"], ConversionStubs.Lines(streams.Result, streams.Result.Store));
    }

    // A variadic call's native method takes the fixed parameters and then the buffer, so each argument keeps its own type,
    // a struct included.
    [Fact]
    public void AVariadicCallsArgumentsKeepTheirOwnTypes()
    {
        var copier = new RecordingCopier();
        var signature = new MethodSignatureModel(Void, [Int32, Pair]);

        var streams = Classifier(copier).Classify(Stub(signature, variadic: true), Import,
            new MethodSignatureModel(Void, [Int32, NativeInt]));

        Assert.Equal(2, streams.Arguments.Length);
        Assert.All(streams.Arguments, argument => Assert.Empty(argument.Marshal));
        Assert.Empty(copier.Directions);
    }

    // A result desktop .NET's runtime marshalling refuses, or NetWasm's does not provide, fails the build, naming why.
    [Theory]
    [InlineData(false, "Invalid managed/unmanaged type combination.")]
    [InlineData(true, "must be a string, a delegate, a SafeHandle or a CriticalHandle")]
    public void ResultsMarshallingCannotReturnFail(bool aClass, string reason)
    {
        var result = aClass ? CliTypeIdentity.Named(Assembly, "Native", "Plain", false) : Int32;
        var import = Import with { MarshalAs = new(aClass ? null : UnmanagedType.I8, []) };

        var exception = Assert.ThrowsAny<Exception>(() => Classifier(null).Classify(
            Stub(new MethodSignatureModel(result, [])), import, new MethodSignatureModel(aClass ? NativeInt : Int32, [])));

        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }

    // What desktop .NET's runtime marshalling refuses, or NetWasm's does not provide, fails the build, naming why.
    [Theory]
    [InlineData("struct", "must lay out natively")]
    [InlineData("widened", "Invalid managed/unmanaged type combination.")]
    [InlineData("variant", "booleans must be paired")]
    [InlineData("class by reference", "must be a string, a delegate, a SafeHandle or a CriticalHandle")]
    [InlineData("string by reference", "a string must be paired with")]
    [InlineData("builder", "StringBuilders must be paired with")]
    [InlineData("array", "Arrays can only be marshaled as LPArray")]
    [InlineData("bools", "Boolean[] must be paired with")]
    [InlineData("structs", "elements must be blittable")]
    [InlineData("objects", "elements must be blittable")]
    public void PositionsMarshallingCannotPassFail(string position, string reason)
    {
        var (parameter, marshalAs, native) = position switch
        {
            "struct" => (Pair, (UnmanagedType?)null, NativeInt),
            "widened" => (Int32, UnmanagedType.I8, Int32),
            "variant" => (Bool, UnmanagedType.VariantBool, Int32),
            "string by reference" => (CliTypeIdentity.ManagedByReference(String), UnmanagedType.I4, NativeInt),
            "builder" => (Builder, UnmanagedType.I4, NativeInt),
            "array" => (CliTypeIdentity.SzArray(Int32), UnmanagedType.I4, NativeInt),
            "bools" => (CliTypeIdentity.SzArray(Bool), UnmanagedType.LPArray, NativeInt),
            "structs" => (CliTypeIdentity.SzArray(Pair), null, NativeInt),
            "objects" => (CliTypeIdentity.SzArray(CliTypeIdentity.Named(Assembly, "Native", "Plain", false)), null, NativeInt),
            _ => (CliTypeIdentity.ManagedByReference(CliTypeIdentity.Named(Assembly, "Native", "Plain", false)), null,
                NativeInt),
        };
        var import = Import with
        {
            MarshalAs = new(null, [marshalAs]) { ArrayElements = position == "bools" ? [UnmanagedType.VariantBool] : [] },
        };

        var exception = Assert.ThrowsAny<Exception>(() => Classifier(null).Classify(
            Stub(new MethodSignatureModel(Void, [parameter])), import, new MethodSignatureModel(Void, [native])));

        Assert.Contains(reason, exception.Message, StringComparison.Ordinal);
    }

    // Strings by reference, builders and arrays whose elements convert go the ways desktop .NET's do: a value by
    // reference and a builder both ways unless [In] or [Out] says otherwise, an array in unless [Out] does.
    [Theory]
    [InlineData("string by reference", NativeParameterFlow.None, true, true)]
    [InlineData("string by reference", NativeParameterFlow.In, true, false)]
    [InlineData("string by reference", NativeParameterFlow.Out, false, true)]
    [InlineData("builder", NativeParameterFlow.None, true, true)]
    [InlineData("builder", NativeParameterFlow.In, true, false)]
    [InlineData("builder", NativeParameterFlow.Out, false, true)]
    [InlineData("bools", NativeParameterFlow.None, true, false)]
    [InlineData("bools", NativeParameterFlow.Out, false, true)]
    [InlineData("bools", NativeParameterFlow.In | NativeParameterFlow.Out, true, true)]
    [InlineData("structs", NativeParameterFlow.None, true, false)]
    [InlineData("structs", NativeParameterFlow.Out, false, true)]
    public void AConvertedArgumentGoesTheWaysItsFlowSays(string position, NativeParameterFlow flow, bool goesIn, bool comesOut)
    {
        var copier = new RecordingCopier();
        var parameter = position switch
        {
            "string by reference" => CliTypeIdentity.ManagedByReference(String),
            "builder" => Builder,
            "bools" => CliTypeIdentity.SzArray(Bool),
            _ => CliTypeIdentity.SzArray(Pair),
        };

        var streams = Classifier(copier).Classify(Stub(new MethodSignatureModel(Void, [parameter])),
            Import with { ParameterFlows = new([flow]) }, new MethodSignatureModel(Void, [NativeInt])).Arguments.Single();
        var calls = ConversionStubs.Lines(streams, streams.Marshal);

        Assert.Equal(comesOut, !streams.Unmarshal.IsEmpty);
        Assert.Equal(goesIn, position switch
        {
            "string by reference" => calls.Contains("StringToCoTaskMemUTF8"),
            "builder" => calls.Contains("LoadInt32 1"),
            "bools" => calls.Any(call => call.StartsWith("ConvertArrayContentsToUnmanaged", StringComparison.Ordinal)),
            _ => copier.Directions.Contains(NativeCopyDirection.ToNative),
        });
    }

    // A delegate passes as a pointer, and comes back as a delegate.
    [Fact]
    public void ADelegatePassesAsAPointer()
    {
        var delegates = new NamedDelegateTypes();
        var callee = delegates.Add("Callee");
        var signature = new MethodSignatureModel(callee, [callee, CliTypeIdentity.ManagedByReference(callee)]);

        var streams = Classifier(null, delegates).Classify(Stub(signature), Import with { ParameterFlows = new([NativeParameterFlow.None, NativeParameterFlow.None]) },
            new MethodSignatureModel(NativeInt, [NativeInt, CliTypeIdentity.ManagedByReference(NativeInt)]));

        Assert.All(streams.Arguments, argument =>
            Assert.Contains("GetFunctionPointerForDelegate<Callee>", ConversionStubs.Lines(argument, argument.Marshal)));
        Assert.Contains("GetDelegateForFunctionPointer<Callee>", ConversionStubs.Lines(streams.Result, streams.Result.Store));
    }

    // One native code cannot call back fails the build, unless it only comes out.
    [Theory]
    [InlineData(NativeParameterFlow.None, false)]
    [InlineData(NativeParameterFlow.In, true)]
    [InlineData(NativeParameterFlow.Out, true)]
    public void ADelegateNativeCodeCannotCallFails(NativeParameterFlow flow, bool byReference)
    {
        var delegates = new NamedDelegateTypes();
        var callee = delegates.Add("Callee", callback: false);
        var signature = new MethodSignatureModel(Void, [byReference ? CliTypeIdentity.ManagedByReference(callee) : callee]);
        void Classify() => Classifier(null, delegates).Classify(Stub(signature), Import with { ParameterFlows = new([flow]) },
            new MethodSignatureModel(Void, [NativeInt]));

        if (flow == NativeParameterFlow.Out)
        {
            Classify();
            return;
        }
        Assert.Contains("cannot call the delegate type 'Callee'", Assert.ThrowsAny<Exception>(Classify).Message, StringComparison.Ordinal);
    }

    // A char array native code reads as UTF-16, and a blittable one, whatever its [MarshalAs] says of the elements, is
    // the array itself, pinned.
    [Theory]
    [InlineData("char", null)]
    [InlineData("char", UnmanagedType.U2)]
    [InlineData("i4", UnmanagedType.U1)]
    public void AnArrayNativeCodeReadsAsItIsIsPinned(string element, UnmanagedType? subtype)
    {
        var import = Import with
        {
            Attributes = System.Reflection.MethodImportAttributes.CharSetUnicode,
            MarshalAs = new(null, [UnmanagedType.LPArray]) { ArrayElements = [subtype] },
        };

        var streams = Classifier(null).Classify(
            Stub(new MethodSignatureModel(Void, [CliTypeIdentity.SzArray(CliTypeIdentity.Primitive(element, CliValueKind.I4))])),
            import, new MethodSignatureModel(Void, [NativeInt])).Arguments.Single();

        Assert.Contains("GetArrayDataReference", ConversionStubs.Lines(streams, [.. streams.Marshal, .. streams.Load]));
        Assert.Equal(["LoadArgument 0", "KeepAlive"], ConversionStubs.Lines(streams, streams.Unmarshal));
    }

    [Fact]
    public void ATypeNoPlannerKnowsIsAnInternalError()
    {
        var signature = new MethodSignatureModel(Void, [Int32]);

        Assert.Throws<InvalidOperationException>(() => new NativeMarshallingClassifier([], []).Classify(Stub(signature), Import, signature));
        Assert.Throws<InvalidOperationException>(() => new NativeMarshallingClassifier([], []).Classify(
            Stub(new MethodSignatureModel(Void, [])), Import, new MethodSignatureModel(Void, [])));
    }

    private static NativeMarshallingClassifier Classifier(INativeStructCopier? copier, NamedDelegateTypes? delegates = null) =>
        NativeMarshallingClassifierFactory.Create(new Definitions(AutoLayout), new NoBases(), new FakeMethodRepository(),
            new NativeBlittableTypeClassifier(new Definitions(AutoLayout), new Fields(null!)), ConversionStubs.Members(), ConversionStubs.Arrays(),
            ConversionStubs.StringBuilders(), new Copiers(copier), delegates ?? new NamedDelegateTypes(), delegates ?? new NamedDelegateTypes());

    private static MethodInstanceModel Stub(MethodSignatureModel signature, bool variadic = false)
    {
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Call", true,
            new(signature.ReturnSignatureType.StackKind, [.. signature.ParameterSignatureTypes.Select(type => type.StackKind)]), 0)
        {
            NativeMarshallingStub = new(new EntityKey(Assembly, 0x06000002)) { Variadic = variadic ? new(1) : null },
        };
        return new(definition, CliTypeIdentity.Named(Assembly, "Native", "Holder", false), [], signature);
    }

    private sealed class RecordingCopier : INativeStructCopier, INativeStructDelegateKeeper, INativeStructStringFreer
    {
        public List<NativeCopyDirection> Directions { get; } = [];

        public int NativeSize => 16;

        public ImmutableArray<CilBodyElement> LoadSize => [];

        public ImmutableArray<CilBodyElement> Copy(ImmutableArray<CilBodyElement> managed, CilBodyLocal buffer,
            NativeCopyDirection direction)
        {
            Directions.Add(direction);
            return [];
        }

        public INativeStructDelegateKeeper Delegates => this;

        public ImmutableArray<CilBodyElement> KeepAlive(ImmutableArray<CilBodyElement> managed) => [];

        public INativeStructStringFreer Strings => this;

        public ImmutableArray<CilBodyElement> Free(CilBodyLocal buffer) => [];
    }

    private sealed class NoBases : IBaseTypeIdentityResolver
    {
        public CliTypeIdentity? GetBaseTypeIdentity(CliTypeIdentity type) => null;
    }

    private sealed class Definitions(TypeDefinitionModel definition) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => definition;
    }

    private sealed class Fields(FieldDefinitionModel field) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => field;
    }
}
