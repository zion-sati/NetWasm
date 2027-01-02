// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class ComparedTypeReaderTests
{
    private const int ObjectToken = 0x02000002;
    private const int TypeToken = 0x02000003;
    private static readonly CliTypeIdentity Open = CliTypeIdentity.GenericParameter(method: true, 0);

    [Theory]
    [InlineData("op_Equality", CilOperation.Call)]
    [InlineData("op_Inequality", CilOperation.CallVirtual)]
    public void AClassComparedWithATypeGivesTheType(string comparison, CilOperation read) =>
        Assert.Equal(Circle, Read(Rows(read: read, comparison: comparison)));

    [Fact]
    public void AnythingElseGivesNone()
    {
        Assert.Null(Read(Rows(type: Open)));
        Assert.Null(Read(Rows(reader: "ToString")));
        Assert.Null(Read(Rows(readerType: TypeToken)));
        Assert.Null(Read(Rows(handle: "GetTypeCode")));
        Assert.Null(Read(Rows(comparison: "Equals")));
        Assert.Null(Read(Rows(read: CilOperation.LoadFunction)));
        Assert.Null(Read(Rows()[..3]));
        Assert.Null(Read(Rows().SetItem(1, new(1, 2, CilOperation.LoadNull, new CilOperand.None()))));
    }

    // As a call of a method the program does not have.
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void ACallOfAMethodThatIsNotKnownGivesNone(int unknown) =>
        Assert.Null(Read(Rows().SetItem(unknown, new(unknown, unknown + 1, CilOperation.Call, new CilOperand.None()))));

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new ComparedTypeReader(null!, new Names()));
        Assert.Throws<ArgumentNullException>(() => new ComparedTypeReader(Resolver.Instance, null!));
    }

    private static CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions) =>
        new ComparedTypeReader(Resolver.Instance, new Names()).Read(instructions, 0);

    private static ImmutableArray<CilInstruction> Rows(
        CilOperation read = CilOperation.Call, string reader = "GetType", int readerType = ObjectToken, CliTypeIdentity? type = null,
        string handle = "GetTypeFromHandle", string comparison = "op_Equality") =>
    [
        new(0, 1, read, Of(reader, readerType)),
        new(1, 2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type ?? Circle)),
        new(2, 3, CilOperation.Call, Of(handle, TypeToken)),
        new(3, 4, CilOperation.Call, Of(comparison, TypeToken)),
    ];

    private static CilOperand.MethodInstance Of(string name, int type) => new(Method(name, 20, 1,
        facts: definition => definition with { DeclaringType = new EntityKey(Assembly, type) }));

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => key.MetadataToken == ObjectToken ? "System.Object" : "System.Type";

        public string Format(MethodDefinitionModel method) => throw new NotSupportedException();
    }
}
