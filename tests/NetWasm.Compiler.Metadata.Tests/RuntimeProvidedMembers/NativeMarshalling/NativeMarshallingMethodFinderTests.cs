// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers.NativeMarshalling;

public sealed class NativeMarshallingMethodFinderTests
{
    private static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    private static readonly MetadataCompilationSnapshot Snapshot = new([], CoreLib, [], [], []);

    // Overloads: M(), M(int), M<T>(), and N().
    [Theory]
    [InlineData("N", null, null, 4)]
    [InlineData("M", 1, null, 3)]
    [InlineData("M", 0, 1, 2)]
    [InlineData("M", 0, 0, 1)]
    public void FindsTheMethodOfTheNameArityAndParameterCount(string name, int? arity, int? parameters, int row)
    {
        var source = new Source();

        var found = new NativeMarshallingMethodFinder(source, Snapshot, source).Find("Space.Type", name, arity, parameters);

        Assert.Equal(new EntityKey(CoreLib, 0x06000000 + row), found.Definition.Key);
        Assert.Equal(CliTypeIdentity.FromDefinition(Source.Type), found.DeclaringType);
        Assert.Equal("Space.Type", source.Asked);
        Assert.Equal(NativeMarshallingMembers.Feature, source.AskedFor);
    }

    [Fact]
    public void TheTypesAreReadOnce()
    {
        var source = new Source();
        var finder = new NativeMarshallingMethodFinder(source, Snapshot, source);

        finder.Find("Space.Type", "N");
        finder.Find("Space.Type", "N");

        Assert.Equal(1, source.Created);
    }

    // A core library without the method, or with more than one that fits, is not one this compiler can use.
    [Theory]
    [InlineData("Missing")]
    [InlineData("M")]
    public void AMissingOrAmbiguousMethodIsReportedByName(string name)
    {
        var source = new Source();

        var exception = Assert.ThrowsAny<Exception>(
            () => new NativeMarshallingMethodFinder(source, Snapshot, source).Find("Space.Type", name));

        Assert.Contains(name, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var source = new Source();

        Assert.Throws<ArgumentNullException>("types", () => new NativeMarshallingMethodFinder(null!, Snapshot, source));
        Assert.Throws<ArgumentNullException>("snapshot", () => new NativeMarshallingMethodFinder(source, null!, source));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeMarshallingMethodFinder(source, Snapshot, null!));
    }

    private sealed class Source : ITypeFinderFactory, ITypeFinder, IMethodRepository
    {
        private static readonly EntityKey Key = new(CoreLib, 0x02000001);

        public static TypeDefinitionModel Type { get; } = new(Key, "Space", "Type", false, [],
            [.. Enumerable.Range(1, 4).Select(row => new EntityKey(CoreLib, 0x06000000 + row))]);

        public int Created { get; private set; }

        public string? Asked { get; private set; }

        public string? AskedFor { get; private set; }

        public ITypeFinder Create(MetadataCompilationSnapshot snapshot)
        {
            Created++;
            return this;
        }

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            (Asked, AskedFor) = (fullName, feature);
            return Type;
        }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            var row = key.MetadataToken - 0x06000000;
            return new(key, Key, row == 4 ? "N" : "M", true, new(CliValueKind.Void, row == 2 ? [CliValueKind.I4] : []), 0)
            {
                GenericArity = row == 3 ? 1 : 0,
            };
        }
    }
}
