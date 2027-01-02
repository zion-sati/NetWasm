// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.FieldValues;

public sealed class ValueFieldReaderTests
{
    private readonly ValueFieldReader _reader = new(new Fields(), new Types());

    // A plain class's field is one node however a body names it, and each instantiation of a generic one's its own.
    [Fact]
    public void AFieldIsOneNodePerInstantiation()
    {
        var named = new CilOperand.Entity(KindField.Definition.Key);
        var plain = _reader.Read(named)!;
        Assert.Same(plain, _reader.Read(named));
        Assert.Equal((KindField.Definition, Node), (plain.Definition, plain.DeclaringType));
        Assert.Equal(plain.Node, _reader.Read(new CilOperand.FieldInstance(KindField))!.Node);

        var box = CliTypeIdentity.GenericInstantiation(Node, [Kind]);
        var other = CliTypeIdentity.GenericInstantiation(Node, [Int]);
        var first = _reader.Read(new CilOperand.FieldInstance(KindField with { DeclaringType = box }))!;
        Assert.Equal(box, first.DeclaringType);
        Assert.NotEqual(first.Node, _reader.Read(new CilOperand.FieldInstance(KindField with { DeclaringType = other }))!.Node);
    }

    [Fact]
    public void AnotherOperandNamesNoField()
    {
        Assert.Null(_reader.Read(new CilOperand.None()));
        Assert.Throws<ArgumentNullException>("operand", () => _reader.Read(null!));
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => KindField.Definition;
    }

    private sealed class Types : ITypeIdentityResolver
    {
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => Node;
    }
}
