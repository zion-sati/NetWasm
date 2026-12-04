// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

// A field access resolves to its place in its struct whether the decoder names the field by its instance or by its
// definition; a static field, another instruction or another operand has no lane.
public sealed class StructLaneFieldResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Lanes");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "", "Pair", isValueType: true);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly FieldDefinitionModel Second = new(new(Assembly, 0x04000002), Owner, "Second", Int, false);
    private static readonly FieldDefinitionModel Shared = new(new(Assembly, 0x04000003), Owner, "Shared", Int, true);

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.StoreField)]
    public void AFieldNamedByItsInstanceOrItsDefinitionResolves(CilOperation operation)
    {
        var resolver = Resolver();

        Assert.Equal((4, Int), resolver.Resolve(Access(operation, new CilOperand.FieldInstance(new(Second, Pair, Int)))));
        Assert.Equal((4, Int), resolver.Resolve(Access(operation, new CilOperand.Entity(Second.Key))));
    }

    [Fact]
    public void StaticFieldsOtherInstructionsAndOperandsHaveNoLane()
    {
        var resolver = Resolver();

        Assert.Null(resolver.Resolve(Access(CilOperation.LoadField, new CilOperand.FieldInstance(new(Shared, Pair, Int)))));
        Assert.Null(resolver.Resolve(Access(CilOperation.LoadField, new CilOperand.Entity(Shared.Key))));
        Assert.Null(resolver.Resolve(Access(CilOperation.LoadStaticField, new CilOperand.Entity(Second.Key))));
        Assert.Null(resolver.Resolve(Access(CilOperation.LoadField, new CilOperand.Index(0))));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!));
        Assert.Throws<ArgumentNullException>(() => new StructLaneFieldResolver(null!, new Fields()));
        Assert.Throws<ArgumentNullException>(() => new StructLaneFieldResolver(new Fields(), null!));
    }

    private static StructLaneFieldResolver Resolver() => new(new Fields(), new Fields());

    private static CilInstruction Access(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private sealed class Fields : IFieldRepository, IInstanceFieldLayoutProvider
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == Second.Key ? Second : Shared;

        public FieldLayout GetFieldLayout(FieldInstanceModel field) => GetFieldLayout(field.Definition.Key);

        public FieldLayout GetFieldLayout(EntityKey field) => new(field == Second.Key ? 4 : 0);
    }
}
