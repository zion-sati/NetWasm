// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Tasks.ConstantRegexes;

namespace NetWasm.Compiler.Tasks.Tests.ConstantRegexes;

public sealed class CallStackEffectReaderTests
{
    private readonly CallStackEffectReader _reader = new();

    [Fact]
    public void ReadsDefinedReferencedGenericAndStandaloneSignatures()
    {
        using var image = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(typeof(CallStackEffectReaderTests).Assembly.Location));
        var metadata = image.GetMetadataReader();
        CallStackEffect Defined(string name) => _reader.Read(metadata, metadata.MethodDefinitions.Single(handle =>
            metadata.StringComparer.Equals(metadata.GetMethodDefinition(handle).Name, name)));

        Assert.Equal(new(0, false, false), Defined(nameof(Samples.StaticNothing)));
        Assert.Equal(new(2, true, true), Defined(nameof(Samples.InstanceTwo)));
        Assert.Equal(new(1, false, true), Defined(nameof(Samples.GenericOne)));
        Assert.Equal(new(0, true, true), Defined(nameof(Samples.ReadOnlyReference)));
        Assert.Equal(new(1, true, false), Defined("set_" + nameof(Samples.Initialized)));
        var specification = metadata.GetTableRowCount(TableIndex.MethodSpec);
        Assert.Contains(new CallStackEffect(1, false, true),
            Enumerable.Range(1, specification).Select(row => _reader.Read(metadata, MetadataTokens.MethodSpecificationHandle(row))));
        Assert.Contains(new CallStackEffect(1, true, false), metadata.MemberReferences.Where(handle =>
            metadata.GetMemberReference(handle).GetKind() == MemberReferenceKind.Method).Select(handle => _reader.Read(metadata, handle)));
    }

    [Fact]
    public void ReadsAPointerCallsSignature()
    {
        using var method = new EmittedMethod(il =>
        {
            il.Emit(System.Reflection.Emit.OpCodes.Ldc_I4_1);
            il.Emit(System.Reflection.Emit.OpCodes.Ldnull);
            il.EmitCalli(System.Reflection.Emit.OpCodes.Calli, CallingConventions.Standard, typeof(void), [typeof(int)], null);
            il.Emit(System.Reflection.Emit.OpCodes.Ret);
        });

        Assert.Equal(new(1, false, false), _reader.Read(method.Metadata, MetadataTokens.StandaloneSignatureHandle(1)));
    }

    [Fact]
    public void ACallOfSomethingElseIsNotCil()
    {
        using var method = new EmittedMethod(il => il.Emit(System.Reflection.Emit.OpCodes.Ret));

        Assert.Throws<BadImageFormatException>(() => _reader.Read(method.Metadata, MetadataTokens.TypeReferenceHandle(1)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, MetadataTokens.TypeReferenceHandle(1)));
    }

    private sealed class Samples
    {
        private int _field;

        public int Initialized { get => _field; init => _field = value; }

        public static void StaticNothing()
        {
        }

        public int InstanceTwo(int left, string right) => left + right.Length + _field;

        public static T GenericOne<T>(T value) => value;

        public ref readonly int ReadOnlyReference() => ref _field;

        public static int Use() => GenericOne(1);
    }
}
