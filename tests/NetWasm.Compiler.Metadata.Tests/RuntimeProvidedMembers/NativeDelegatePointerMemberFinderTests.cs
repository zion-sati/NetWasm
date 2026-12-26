// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegatePointerMemberFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    [Fact]
    public void FindsAMemberByName()
    {
        var source = new Source("Of", "StubOf");

        var found = new NativeDelegatePointerMemberFinder(source, Snapshot, source).Find("StubOf");

        Assert.Equal("System.Runtime.InteropServices.NativeDelegatePointer", source.Asked);
        Assert.Equal(0x06000002, found.Definition.Key.MetadataToken);
        Assert.Equal("System.Runtime.InteropServices.NativeDelegatePointer", found.DeclaringType.CoreLibFullName);
        Assert.Equal(found.Definition.Signature, found.Signature);
    }

    // A core library without it is not one this compiler can use.
    [Fact]
    public void AMissingMemberIsReportedByName()
    {
        var source = new Source("Of");

        var exception = Assert.ThrowsAny<Exception>(() => new NativeDelegatePointerMemberFinder(source, Snapshot, source).Find("StubOf"));

        Assert.Contains("StubOf", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var source = new Source();

        Assert.Throws<ArgumentNullException>("types", () => new NativeDelegatePointerMemberFinder(null!, Snapshot, source));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeDelegatePointerMemberFinder(source, null!, source));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeDelegatePointerMemberFinder(source, Snapshot, null!));
    }

    // The table with methods of these names, in order.
    private sealed class Source(params string[] names) : ITypeFinderFactory, ITypeFinder, IMethodRepository
    {
        private static readonly EntityKey Key = new(CoreLib, 0x02000001);

        public string? Asked { get; private set; }

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Asked = fullName;
            return new(Key, "System.Runtime.InteropServices", "NativeDelegatePointer", false, [],
                [.. names.Select((_, index) => new EntityKey(CoreLib, 0x06000001 + index))]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new(key, Key, names[key.MetadataToken - 0x06000001], true, new MethodSignatureModel(CliValueKind.Void, []), 1);
    }
}
