// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests;

using static NativeImportMetadata;

public sealed class NativeImportDeclarationReaderTests
{
    private static readonly string[] HResultFixtureMethods = ["Preserved", "Translated", "Managed"];

    // The declaration reader with fakes for its two actors: it reads the library, entry point and calling convention
    // itself, and takes what the parameters and the attributes say from them.
    [Fact]
    public void ComposesTheDeclarationFromTheFactsOfItsActors()
    {
        using var fixture = Create();
        var flows = new NativeParameterFlows([NativeParameterFlow.In]);
        var marshalAs = new NativeMarshalAsTypes(System.Runtime.InteropServices.UnmanagedType.I4, [null]);
        var parameters = new Parameters(new NativeParameterFacts(flows, marshalAs, true));
        var attributes = new Attributes(new NativeImportAttributeFacts(true, "unsupported"));
        var method = fixture.Reader.GetMethodDefinition(fixture.Method);

        var declaration = new NativeImportDeclarationReader(parameters, attributes).Read(fixture.Reader, method);

        Assert.NotNull(declaration);
        Assert.Equal("logical-library", declaration.LibraryName);
        Assert.Equal("native_entry", declaration.EntryPoint);
        Assert.Same(flows, declaration.ParameterFlows);
        Assert.Same(marshalAs, declaration.MarshalAs);
        Assert.True(declaration.HasMarshalling);
        Assert.True(declaration.HasWasmImportLinkage);
        Assert.Equal("unsupported", declaration.UnsupportedCallingConvention);
        Assert.Equal(0, parameters.Count);
        Assert.Equal(method.GetImport().Name, attributes.Import!.Value.Name);
    }

    // The signature's parameter count follows its generic parameter count.
    [Fact]
    public void AGenericSignatureHandsOnItsParameterCount()
    {
        using var image = new PEReader(ImmutableArray.Create(GenericImportImage()));
        var metadata = image.GetMetadataReader();
        var parameters = new Parameters(new NativeParameterFacts(NativeParameterFlows.None, NativeMarshalAsTypes.None, false));

        new NativeImportDeclarationReader(parameters, new Attributes(new NativeImportAttributeFacts(false, null)))
            .Read(metadata, metadata.GetMethodDefinition(MetadataTokens.MethodDefinitionHandle(1)));

        Assert.Equal(2, parameters.Count);
    }

    [Fact]
    public void AMethodThatIsNoImportAsksNeitherActor()
    {
        using var fixture = Create(pinvoke: false);
        var parameters = new Parameters(new NativeParameterFacts(NativeParameterFlows.None, NativeMarshalAsTypes.None, false));
        var attributes = new Attributes(new NativeImportAttributeFacts(false, null));

        Assert.Null(new NativeImportDeclarationReader(parameters, attributes).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method)));
        Assert.Null(parameters.Count);
        Assert.Null(attributes.Import);
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new NativeImportDeclarationReader(
            null!, new Attributes(new NativeImportAttributeFacts(false, null))));
        Assert.Throws<ArgumentNullException>(() => new NativeImportDeclarationReader(
            new Parameters(new NativeParameterFacts(NativeParameterFlows.None, NativeMarshalAsTypes.None, false)), null!));
    }

    [Fact]
    public void OrdinaryManagedMethodsDoNotActivateNativeInterop()
    {
        using var fixture = Create(pinvoke: false);
        Assert.Null(((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsExactImportIdentityFlagsAndVarargFacts(bool varargs)
    {
        using var fixture = Create(varargs: varargs);
        var declaration = ((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Equal("logical-library", declaration.LibraryName);
        Assert.Equal("native_entry", declaration.EntryPoint);
        Assert.Equal(MethodImportAttributes.CallingConventionCDecl |
            MethodImportAttributes.ExactSpelling, declaration.Attributes);
        Assert.Equal(varargs, declaration.IsVarArg);
        Assert.False(declaration.HasMarshalling);
        Assert.Null(declaration.UnsupportedCallingConvention);
    }

    // A descriptor longer than one native type (an array of I4 here) is marshalling NetWasm cannot express.
    [Fact]
    public void PreservesMissingProviderAndMarshallingAsReachedValidationFacts()
    {
        using var fixture = Create(module: false, marshalling: [0x2A, 0x07]);
        var declaration = ((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Empty(declaration.LibraryName);
        Assert.True(declaration.HasMarshalling);
        Assert.Equal(NativeMarshalAsTypes.None, declaration.MarshalAs);
    }

    // One native type a stub converts to or accepts (I4) is recorded for its position; an unknown one (an
    // interface, 0x1C) is marshalling NetWasm cannot express.
    [Theory]
    [InlineData((byte)0x07, false)]
    [InlineData((byte)0x1C, true)]
    public void RecordsASingleNativeTypeItCanExpress(byte nativeType, bool hasMarshalling)
    {
        using var fixture = Create(marshalling: [nativeType]);
        var declaration = ((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method))!;

        Assert.Equal(hasMarshalling, declaration.HasMarshalling);
        Assert.Equal(hasMarshalling ? null : System.Runtime.InteropServices.UnmanagedType.I4, declaration.MarshalAs.Result);
    }

    [Theory]
    [InlineData("SuppressGCTransitionAttribute", false)]
    [InlineData("SuppressGCTransitionAttribute", true)]
    [InlineData("UnmanagedCallConvAttribute", false)]
    [InlineData("UnmanagedCallConvAttribute", true)]
    [InlineData("OtherAttribute", false)]
    [InlineData("OtherAttribute", true)]
    [InlineData("WasmImportLinkageAttribute", false)]
    [InlineData("WasmImportLinkageAttribute", true)]
    public void IgnoresSuppressionAndReadsAnEmptyUnmanagedCallConv(
        string attribute, bool localConstructor)
    {
        using var fixture = Create(attribute: attribute, localConstructor: localConstructor, winApi: true);
        var declaration = ((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Equal(attribute == "WasmImportLinkageAttribute", declaration.HasWasmImportLinkage);
        Assert.Null(declaration.UnsupportedCallingConvention);
    }

    // What desktop .NET 11 does with each: [UnmanagedCallConv] names the convention of a Winapi
    // import, where Cdecl, Stdcall and Thiscall are its C convention, SuppressGCTransition and
    // MemberFunction modify it, an unknown type is ignored, and Fastcall, Swift and two base
    // conventions fail; a DllImport that names its own convention ignores the attribute.
    [Fact]
    public void ReadsTheConventionsUnmanagedCallConvNamesAsDesktopDoes()
    {
        using var assets = TestAssets.Create();
        var path = assets.CompileUnsafeSource(
            "NativeImportConventionMetadata",
            """
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public sealed class UnknownConvention { }

            public static class Native
            {
                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv]
                public static extern int Default(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
                public static extern int Cdecl(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvStdcall)])]
                public static extern int Stdcall(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvThiscall), typeof(CallConvMemberFunction)])]
                public static extern int ThiscallMember(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl), typeof(CallConvSuppressGCTransition)])]
                public static extern int Suppressed(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(UnknownConvention)])]
                public static extern int Unknown(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvFastcall)])]
                public static extern int Fastcall(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvSwift)])]
                public static extern int Swift(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl), typeof(CallConvStdcall)])]
                public static extern int Both(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
                [UnmanagedCallConv(CallConvs = [typeof(CallConvFastcall)])]
                public static extern int OwnConvention(int value);
            }
            """);

        using var assembly = ManagedAssemblyTestFactory.Load(path);
        var methods = assembly.Methods.Values.ToDictionary(method => method.Name, method => method.NativeImport!);

        foreach (var supported in new[] { "Default", "Cdecl", "Stdcall", "ThiscallMember", "Suppressed", "Unknown" })
        {
            Assert.Null(methods[supported].UnsupportedCallingConvention);
            Assert.Equal(MethodImportAttributes.CallingConventionWinApi,
                methods[supported].Attributes & MethodImportAttributes.CallingConventionMask);
        }
        Assert.Equal("calling convention 'System.Runtime.CompilerServices.CallConvFastcall' is not supported",
            methods["Fastcall"].UnsupportedCallingConvention);
        Assert.Contains("CallConvSwift' is not supported", methods["Swift"].UnsupportedCallingConvention, StringComparison.Ordinal);
        Assert.Contains("are both named", methods["Both"].UnsupportedCallingConvention, StringComparison.Ordinal);
        Assert.Null(methods["OwnConvention"].UnsupportedCallingConvention);
        Assert.Equal(MethodImportAttributes.CallingConventionStdCall,
            methods["OwnConvention"].Attributes & MethodImportAttributes.CallingConventionMask);
    }

    // PreserveSig=false asks for HRESULT translation; an assembly's [DisableRuntimeMarshalling] reaches each of its
    // methods.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsHResultTranslationAndDisabledRuntimeMarshalling(bool disabled)
    {
        using var assets = TestAssets.Create();
        var path = assets.CompileUnsafeSource(
            "NativeImportHResultMetadata" + disabled,
            "using System.Runtime.InteropServices;\n" +
            (disabled ? "[assembly: System.Runtime.CompilerServices.DisableRuntimeMarshalling]\n" : "") +
            """

            public static class Native
            {
                [DllImport("mule", EntryPoint = "e")]
                public static extern int Preserved(int value);
                [DllImport("mule", EntryPoint = "e", PreserveSig = false)]
                public static extern int Translated(int value);
                public static int Managed(int value) => value;
            }
            """);

        using var assembly = ManagedAssemblyTestFactory.Load(path);
        var methods = assembly.Methods.Values.ToDictionary(method => method.Name);

        Assert.False(methods["Preserved"].NativeImport!.TranslatesHResult);
        Assert.True(methods["Translated"].NativeImport!.TranslatesHResult);
        Assert.All(HResultFixtureMethods, name => Assert.Equal(disabled, methods[name].DisablesRuntimeMarshalling));
    }

    [Fact]
    public void UnrelatedGenericAttributesDoNotClaimNativeBoundarySemantics()
    {
        using var fixture = Create(attribute: "OtherAttribute`1", genericAttribute: true);

        var declaration = ((INativeImportDeclarationReader)NativeImportReaders.Create()).Read(
            fixture.Reader, fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Equal("logical-library", declaration.LibraryName);
        Assert.Equal("native_entry", declaration.EntryPoint);
        Assert.False(declaration.HasMarshalling);
        Assert.Null(declaration.UnsupportedCallingConvention);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Other")]
    [InlineData(false, "CallConvs")]
    public void RejectsNonCanonicalUnmanagedCallConvPayloads(
        bool fixedArgument,
        string? namedArgument)
    {
        using var fixture = Create(
            attribute: "UnmanagedCallConvAttribute",
            fixedArgument: fixedArgument,
            namedArgument: namedArgument,
            winApi: true);

        var declaration = NativeImportReaders.Create().Read(
            fixture.Reader,
            fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Equal("[UnmanagedCallConv] sets more than its CallConvs", declaration.UnsupportedCallingConvention);
    }

    // A DllImport that names its own convention never reads [UnmanagedCallConv], as on desktop .NET.
    [Fact]
    public void AnImportsOwnConventionIgnoresUnmanagedCallConv()
    {
        using var fixture = Create(attribute: "UnmanagedCallConvAttribute", fixedArgument: true);

        var declaration = NativeImportReaders.Create().Read(
            fixture.Reader,
            fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Null(declaration.UnsupportedCallingConvention);
    }

    // A null type among CallConvs names no convention, as an unknown type does not.
    [Fact]
    public void IgnoresNullSerializedCallingConventionType()
    {
        using var fixture = Create(
            attribute: "UnmanagedCallConvAttribute",
            nullCallConvention: true,
            winApi: true);

        var declaration = NativeImportReaders.Create().Read(
            fixture.Reader,
            fixture.Reader.GetMethodDefinition(fixture.Method));

        Assert.NotNull(declaration);
        Assert.Null(declaration.UnsupportedCallingConvention);
    }

    // A generic method signature carries its generic parameter count before the parameter count; the parameters'
    // [In] and [Out] still read in order. (C# never emits a generic P/Invoke, but metadata can hold one.)
    [Fact]
    public void ReadsTheParameterFlowsOfAGenericSignature()
    {
        using var image = new PEReader(ImmutableArray.Create(GenericImportImage()));
        var metadata = image.GetMetadataReader();
        var method = metadata.GetMethodDefinition(MetadataTokens.MethodDefinitionHandle(1));

        var declaration = NativeImportReaders.Create().Read(metadata, method);

        Assert.NotNull(declaration);
        Assert.Equal("native", declaration.LibraryName);
        Assert.Equal("call", declaration.EntryPoint);
        Assert.Equal(NativeParameterFlow.Out, declaration.ParameterFlows[0]);
        Assert.Equal(NativeParameterFlow.In, declaration.ParameterFlows[1]);
    }

    private sealed class Parameters(NativeParameterFacts facts) : INativeParameterFactsReader
    {
        public int? Count { get; private set; }

        public NativeParameterFacts Read(MetadataReader metadata, MethodDefinition method, int parameterCount)
        {
            Count = parameterCount;
            return facts;
        }
    }

    private sealed class Attributes(NativeImportAttributeFacts facts) : INativeImportAttributeReader
    {
        public MethodImport? Import { get; private set; }

        public NativeImportAttributeFacts Read(MetadataReader metadata, MethodDefinition method, MethodImport import)
        {
            Import = import;
            return facts;
        }
    }
}
