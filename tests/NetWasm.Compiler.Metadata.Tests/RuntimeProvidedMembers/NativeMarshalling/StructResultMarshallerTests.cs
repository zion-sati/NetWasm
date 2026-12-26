// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

using static CilBodyElements;

public sealed class StructResultMarshallerTests
{
    private static readonly CliTypeIdentity Named = CliTypeIdentity.Named(new("Native"), "Native", "Named", isValueType: true);
    private static readonly CliTypeIdentity Pointer = CliTypeIdentity.UnmanagedPointer(CliTypeIdentity.FromStackKind(CliValueKind.Void));

    // Native code hands its strings over with the struct, so they are freed once they are read, whichever way it returns.
    [Fact]
    public void TheStringsOfTheResultAreFreedAfterItConverts()
    {
        var source = new NativeStructSource();
        var text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
        var type = source.Add("Named", fields: [("Name", text, null)]);
        var copier = new NativeStructCopierFactory(new NativeStructLayoutPlannerFactory().Create(source))
            .Create(type, new(ConversionStubs.Members(), BestFit: false, ThrowOnUnmappableChar: false))!;

        foreach (var scalar in new[] { null, Pointer })
        {
            var streams = StructResultMarshaller.Plan(Named, copier, scalar);
            var store = ConversionStubs.Lines(streams, streams.Store).Where(line => line is "PtrToStringUTF8" or "FreeCoTaskMem");

            Assert.Equal(["PtrToStringUTF8", "PtrToStringUTF8", "FreeCoTaskMem", "FreeCoTaskMem"], store);
            Assert.Equal(["LoadLocal 1"], ConversionStubs.Lines(streams, streams.Load));
            Assert.Equal(scalar is null, !streams.Leading.IsEmpty);
        }
    }
}
