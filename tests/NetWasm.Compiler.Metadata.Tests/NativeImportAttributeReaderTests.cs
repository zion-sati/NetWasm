// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Metadata.Tests;

using static NativeImportMetadata;

public sealed class NativeImportAttributeReaderTests
{
    private readonly INativeImportAttributeReader _reader =
        Assert.IsAssignableFrom<INativeImportAttributeReader>(new NativeImportAttributeReader());

    [Fact]
    public void AnImportWithoutAttributesHasNoFacts()
    {
        using var fixture = Create();

        var facts = Read(fixture);

        Assert.False(facts.HasWasmImportLinkage);
        Assert.Null(facts.UnsupportedCallingConvention);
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
    public void OnlyWasmImportLinkageIsFlaggedAndAnEmptyUnmanagedCallConvNamesNothing(
        string attribute, bool localConstructor)
    {
        using var fixture = Create(attribute: attribute, localConstructor: localConstructor, winApi: true);

        var facts = Read(fixture);

        Assert.Equal(attribute == "WasmImportLinkageAttribute", facts.HasWasmImportLinkage);
        Assert.Null(facts.UnsupportedCallingConvention);
    }

    [Fact]
    public void UnrelatedGenericAttributesClaimNothing()
    {
        using var fixture = Create(attribute: "OtherAttribute`1", genericAttribute: true);

        var facts = Read(fixture);

        Assert.False(facts.HasWasmImportLinkage);
        Assert.Null(facts.UnsupportedCallingConvention);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Other")]
    [InlineData(false, "CallConvs")]
    public void RejectsNonCanonicalUnmanagedCallConvPayloads(bool fixedArgument, string? namedArgument)
    {
        using var fixture = Create(
            attribute: "UnmanagedCallConvAttribute",
            fixedArgument: fixedArgument,
            namedArgument: namedArgument,
            winApi: true);

        Assert.Equal("[UnmanagedCallConv] sets more than its CallConvs", Read(fixture).UnsupportedCallingConvention);
    }

    // A DllImport that names its own convention never reads [UnmanagedCallConv], as on desktop .NET.
    [Fact]
    public void AnImportsOwnConventionIgnoresUnmanagedCallConv()
    {
        using var fixture = Create(attribute: "UnmanagedCallConvAttribute", fixedArgument: true);

        Assert.Null(Read(fixture).UnsupportedCallingConvention);
    }

    // A null type among CallConvs names no convention, as an unknown type does not.
    [Fact]
    public void IgnoresNullSerializedCallingConventionType()
    {
        using var fixture = Create(attribute: "UnmanagedCallConvAttribute", nullCallConvention: true, winApi: true);

        Assert.Null(Read(fixture).UnsupportedCallingConvention);
    }

    // What desktop .NET 11 does with each: [UnmanagedCallConv] names the convention of a Winapi import, where Cdecl is
    // its C convention, an unknown type is ignored, and Fastcall, Swift and two base conventions fail; a DllImport that
    // names its own convention ignores the attribute.
    [Fact]
    public void ReadsTheConventionsUnmanagedCallConvNamesAsDesktopDoes()
    {
        using var assets = TestAssets.Create();
        var path = assets.CompileUnsafeSource(
            "NativeImportAttributeConventions",
            """
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public sealed class UnknownConvention { }

            public static class Native
            {
                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
                public static extern int Cdecl(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(UnknownConvention)])]
                public static extern int Unknown(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvFastcall)])]
                public static extern int Fastcall(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true), UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl), typeof(CallConvStdcall)])]
                public static extern int Both(int value);

                [DllImport("mule", EntryPoint = "e", ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
                [UnmanagedCallConv(CallConvs = [typeof(CallConvFastcall)])]
                public static extern int OwnConvention(int value);
            }
            """);

        using var image = new PEReader(File.OpenRead(path));
        var metadata = image.GetMetadataReader();
        var facts = new Dictionary<string, NativeImportAttributeFacts>();
        foreach (var handle in metadata.MethodDefinitions)
        {
            var method = metadata.GetMethodDefinition(handle);
            if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0)
            {
                facts[metadata.GetString(method.Name)] = _reader.Read(metadata, method, method.GetImport());
            }
        }

        Assert.Null(facts["Cdecl"].UnsupportedCallingConvention);
        Assert.Null(facts["Unknown"].UnsupportedCallingConvention);
        Assert.Equal("calling convention 'System.Runtime.CompilerServices.CallConvFastcall' is not supported",
            facts["Fastcall"].UnsupportedCallingConvention);
        Assert.Contains("are both named", facts["Both"].UnsupportedCallingConvention, StringComparison.Ordinal);
        Assert.Null(facts["OwnConvention"].UnsupportedCallingConvention);
    }

    private NativeImportAttributeFacts Read(MetadataFixture fixture)
    {
        var method = fixture.Reader.GetMethodDefinition(fixture.Method);
        return _reader.Read(fixture.Reader, method, method.GetImport());
    }
}
