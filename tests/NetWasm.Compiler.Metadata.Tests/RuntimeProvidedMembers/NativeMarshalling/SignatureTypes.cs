// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Arguments;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling.Results;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

// Types of native signatures, and the requests that pass or return them.
internal static class SignatureTypes
{
    public const string Method = "Native.Call";

    private static readonly AssemblyIdentity Assembly = new("Native");

    public static readonly CliTypeIdentity Int32Type = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    public static readonly CliTypeIdentity BoolType = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    public static readonly CliTypeIdentity CharType = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    public static readonly CliTypeIdentity StringType = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity ObjectType = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    public static readonly CliTypeIdentity PairType = CliTypeIdentity.Named(Assembly, "Native", "Pair", isValueType: true);
    public static readonly CliTypeIdentity HandleType = CliTypeIdentity.Named(Assembly, "Native", "FileHandle", isValueType: false);
    public static readonly CliTypeIdentity NativeIntType = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    public static readonly CliTypeIdentity HandleRefType =
        CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Runtime.InteropServices", "HandleRef", isValueType: true);
    public static readonly CliTypeIdentity BuilderType =
        CliTypeIdentity.Named(new(CoreLibrary.Name), "System.Text", "StringBuilder", isValueType: false);

    public static NativeArgumentRequest Argument(CliTypeIdentity type, NativeParameterFlow flow = NativeParameterFlow.None,
        UnmanagedType? marshalAs = null, CliTypeIdentity? native = null) =>
        new(0, type, native ?? type, marshalAs, null, default, flow, Method);

    public static NativeResultRequest Result(CliTypeIdentity type, UnmanagedType? marshalAs = null, CliTypeIdentity? native = null,
        bool throughPointer = false) => new(type, native ?? type, throughPointer, marshalAs, default, Method);

    public static CliTypeIdentity Ref(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);

    public static string[] Lines(NativeArgumentStreams? streams) =>
        [.. ConversionStubs.Lines(streams!, streams!.Marshal), "call", .. ConversionStubs.Lines(streams, streams.Load), "after",
            .. ConversionStubs.Lines(streams, streams.Unmarshal), "finally", .. ConversionStubs.Lines(streams, streams.Cleanup)];

    public static void Rejects(string expected, Action plan)
    {
        var exception = Assert.Throws<CompilerException>(plan);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCode.NativeInterop, exception.Diagnostic.Code);
    }
}
