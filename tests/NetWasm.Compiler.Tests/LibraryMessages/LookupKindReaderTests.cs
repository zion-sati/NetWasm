// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.LibraryMessages.LookupBodies;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// A lookup of a key returns the key, or the key's text in its library's table, or something not known.
public sealed class LookupKindReaderTests
{
    [Fact]
    public void ALookupReturnsItsKeyOrTheKeysText()
    {
        Assert.Equal(new(true, null), Reader(returnsKey: true).Read(Lookup()));
        Assert.Equal(new(false, Table), Reader(table: Table).Read(Lookup()));
        Assert.Equal(default, Reader().Read(Lookup()));
    }

    // Only a static method of one string that returns a string, whose call runs nothing else, is read at all.
    [Fact]
    public void AMethodOfAnotherShapeIsNotRead()
    {
        var reader = Reader(returnsKey: true);
        MethodInstanceModel[] others =
        [
            Method("Lookup", isStatic: false, parameters: [StringType], result: StringType),
            Method("Lookup", parameters: [StringType, StringType], result: StringType),
            Method("Lookup", parameters: [Bool], result: StringType),
            Method("Lookup", parameters: [StringType]),
            Changed(definition => definition with { IsVirtual = true }),
            Changed(definition => definition with { IsNoInlining = true }),
            Changed(definition => definition with { GenericArity = 1 }),
            Lookup() with { DeclaringType = CliTypeIdentity.GenericInstantiation(Lookup().DeclaringType, [StringType]) },
        ];
        Assert.All(others, method => Assert.Equal(default, reader.Read(method)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ALookupWhoseTypeInitializesPreciselyOrWhoseBodyIsUnreadableIsNotKnown(bool precise, bool readable) =>
        Assert.Equal(default, Reader(returnsKey: true, precise: precise, readable: readable).Read(Lookup()));

    [Fact]
    public void RejectsMissingInputs()
    {
        var bodies = new Bodies(null);
        var types = new Types();
        var constructors = new Constructors(false);
        var arguments = new Arguments(false);
        var tables = new Tables(null);
        Assert.Throws<ArgumentNullException>(() => new LookupKindReader(null!, types, constructors, arguments, tables));
        Assert.Throws<ArgumentNullException>(() => new LookupKindReader(bodies, null!, constructors, arguments, tables));
        Assert.Throws<ArgumentNullException>(() => new LookupKindReader(bodies, types, null!, arguments, tables));
        Assert.Throws<ArgumentNullException>(() => new LookupKindReader(bodies, types, constructors, null!, tables));
        Assert.Throws<ArgumentNullException>(() => new LookupKindReader(bodies, types, constructors, arguments, null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    private static LookupKindReader Reader(bool returnsKey = false, CliTypeIdentity? table = null, bool precise = false, bool readable = true) =>
        new(new Bodies(readable ? LookupBody() : null), new Types(), new Constructors(precise), new Arguments(returnsKey), new Tables(table));

    private static MethodInstanceModel Changed(Func<MethodDefinitionModel, MethodDefinitionModel> change) =>
        Lookup() with { Definition = change(Lookup().Definition) };

    private sealed class Arguments(bool returnsKey) : IReturnedArgumentClassifier
    {
        public bool Classify(CilMethodBody body) => returnsKey;
    }

    private sealed class Tables(CliTypeIdentity? table) : IResourceTableLookupReader
    {
        public CliTypeIdentity? Read(CilMethodBody body) => table;
    }

    private sealed class Types : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "System", "SR", false, [], []);
    }

    private sealed class Constructors(bool precise) : IPreciseStaticConstructorClassifier
    {
        public bool Classify(TypeDefinitionModel type) => precise;
    }
}
