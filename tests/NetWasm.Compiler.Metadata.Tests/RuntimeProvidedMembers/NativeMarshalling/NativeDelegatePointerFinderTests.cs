// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeDelegatePointerFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    [Fact]
    public void FindsTheWrappersPointer()
    {
        var source = new Source("s_wrappers", "NativeFunctionPointer");

        var field = new NativeDelegatePointerFinder(source, Snapshot, source).Find();

        Assert.Equal("System.Runtime.InteropServices.NativeFunctionPointerWrapper", source.Asked);
        Assert.Equal(0x04000002, field.Definition.Key.MetadataToken);
        Assert.Equal(field.Definition.SignatureType, field.FieldType);
        Assert.Equal(CliTypeIdentity.FromDefinition(Source.Wrapper([])), field.DeclaringType);
    }

    // A core library without it is not one this compiler can use.
    [Fact]
    public void AMissingFieldIsReportedByName()
    {
        var source = new Source("s_wrappers");

        var exception = Assert.ThrowsAny<Exception>(() => new NativeDelegatePointerFinder(source, Snapshot, source).Find());

        Assert.Contains("NativeFunctionPointer", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var source = new Source();

        Assert.Throws<ArgumentNullException>("types", () => new NativeDelegatePointerFinder(null!, Snapshot, source));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeDelegatePointerFinder(source, null!, source));
        Assert.Throws<ArgumentNullException>("fields", () => new NativeDelegatePointerFinder(source, Snapshot, null!));
    }

    // The wrapper with fields of these names, in order.
    private sealed class Source(params string[] names) : ITypeFinderFactory, ITypeFinder, IFieldRepository
    {
        private static readonly EntityKey Key = new(CoreLib, 0x02000001);

        public string? Asked { get; private set; }

        public static TypeDefinitionModel Wrapper(IEnumerable<EntityKey> fields) =>
            new(Key, "System.Runtime.InteropServices", "NativeFunctionPointerWrapper", false, [.. fields], []);

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked = fullName;
            return Wrapper(names.Select((_, index) => new EntityKey(CoreLib, 0x04000001 + index)));
        }

        public FieldDefinitionModel GetField(EntityKey key) => new(key, Key, names[key.MetadataToken - 0x04000001],
            CliValueKind.NativeInt, false);
    }
}
