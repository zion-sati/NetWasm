// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeLastErrorMemberFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    // Each member is Marshal's method of its name, on Marshal itself.
    [Fact]
    public void FindsMarshalsErrorMembers()
    {
        var source = new Source("SetLastPInvokeError", "GetLastPInvokeError", "GetLastSystemError", "SetLastSystemError");

        var members = new NativeLastErrorMemberFinder(source, Snapshot, source).Find();

        Assert.Equal("System.Runtime.InteropServices.Marshal", source.Asked);
        Assert.Equal("a DllImport with SetLastError", source.AskedFor);
        Assert.Equal([0x06000004, 0x06000003, 0x06000001], new[] { members.SetLastSystemError, members.GetLastSystemError,
            members.SetLastPInvokeError }.Select(member => member.Definition.Key.MetadataToken));
        Assert.All([members.SetLastSystemError, members.GetLastSystemError, members.SetLastPInvokeError],
            member => Assert.Equal(CliTypeIdentity.FromDefinition(Source.Marshal([])), member.DeclaringType));
    }

    // A core library without one of them is not one this compiler can use.
    [Fact]
    public void AMissingMemberIsReportedByName()
    {
        var source = new Source("SetLastPInvokeError", "SetLastSystemError");

        var exception = Assert.ThrowsAny<Exception>(() => new NativeLastErrorMemberFinder(source, Snapshot, source).Find());

        Assert.Contains("GetLastSystemError", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var source = new Source();

        Assert.Throws<ArgumentNullException>("types", () => new NativeLastErrorMemberFinder(null!, Snapshot, source));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeLastErrorMemberFinder(source, null!, source));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeLastErrorMemberFinder(source, Snapshot, null!));
    }

    // Marshal with methods of these names, in order.
    private sealed class Source(params string[] names) : ITypeFinderFactory, ITypeFinder, IMethodRepository
    {
        private static readonly EntityKey Key = new(CoreLib, 0x02000001);

        public string? Asked { get; private set; }

        public string? AskedFor { get; private set; }

        public static TypeDefinitionModel Marshal(IEnumerable<EntityKey> methods) =>
            new(Key, "System.Runtime.InteropServices", "Marshal", false, [], [.. methods]);

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot) => this;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            (Asked, AskedFor) = (fullName, feature);
            return Marshal(names.Select((_, index) => new EntityKey(CoreLib, 0x06000001 + index)));
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, Key, names[key.MetadataToken - 0x06000001], true,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
    }
}
