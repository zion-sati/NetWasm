// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddedFields;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.AddedFields;

public sealed class AddedFieldAccessRewriterTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly EntityKey Item = new(App, 0x02000002);
    private static readonly FieldDefinitionModel Laid = Field(0x04000001, false);
    private static readonly FieldDefinitionModel Added = Field(0x04000002, true);
    private readonly Parts _parts = new();

    // The object, and a stored value, are on the stack already; the field's name goes above them.
    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.LoadFieldAddress)]
    public void AnAccessOfAnAddedFieldCallsItsAccessor(CilOperation operation)
    {
        var body = Body((CilOperation.LoadArgument, new CilOperand.Index(0)), (operation, new CilOperand.Entity(Added.Key)), (CilOperation.Return, new CilOperand.None()));

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal([CilOperation.LoadArgument, CilOperation.LoadString, CilOperation.Call, CilOperation.Return], rewritten.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(new CilOperand.UserString(Added.Key.ToString()), rewritten.Instructions[1].Operand);
        Assert.Same(_parts.Accessor, Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[2].Operand).Value);
        Assert.Equal((operation, Added.SignatureType), _parts.Asked);
        Assert.Equal(body.MaxStack + 1, rewritten.MaxStack);
    }

    // A generic class's field has the type the instance gives it.
    [Fact]
    public void AFieldOfAnInstanceHasTheInstancesType()
    {
        var text = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
        var field = new FieldInstanceModel(Added, text, text);

        Rewriter().Rewrite(Body((CilOperation.LoadField, new CilOperand.FieldInstance(field))));

        Assert.Equal((CilOperation.LoadField, text), _parts.Asked);
    }

    [Fact]
    public void AnAccessorHasNoPrefixes()
    {
        var rewritten = Rewriter().Rewrite(Body((CilOperation.Unaligned, new CilOperand.Index(1)), (CilOperation.Volatile, new CilOperand.None()),
            (CilOperation.LoadField, new CilOperand.Entity(Added.Key))));

        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.LoadString, CilOperation.Call], rewritten.Instructions.Select(instruction => instruction.Operation));
    }

    [Fact]
    public void ABodyWithoutOneIsLeftAlone()
    {
        var body = Body((CilOperation.Volatile, new CilOperand.None()), (CilOperation.LoadField, new CilOperand.Entity(Laid.Key)),
            (CilOperation.LoadTypeToken, new CilOperand.Entity(Item)), (CilOperation.LoadFieldToken, new CilOperand.Entity(Added.Key)));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void RequiresItsArgumentsAndCollaborators()
    {
        var splicer = new ReplacedInstructionSplicer();
        Assert.Throws<ArgumentNullException>("fields", () => new AddedFieldAccessRewriter(null!, _parts, splicer));
        Assert.Throws<ArgumentNullException>("accessors", () => new AddedFieldAccessRewriter(_parts, null!, splicer));
        Assert.Throws<ArgumentNullException>("splicer", () => new AddedFieldAccessRewriter(_parts, _parts, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter().Rewrite(null!));
    }

    private AddedFieldAccessRewriter Rewriter() => new(_parts, _parts, new ReplacedInstructionSplicer());

    private static CilMethodBody Body(params (CilOperation Operation, CilOperand Operand)[] code) => SoleAllocatedTypeFixtures.Trivial().Body with
    {
        Instructions = [.. code.Select((op, at) => new CilInstruction(at, at + 1, op.Operation, op.Operand))],
    };

    private static FieldDefinitionModel Field(int token, bool added) =>
        new(new(App, token), Item, $"Field{token}", CliTypeIdentity.FromStackKind(CliValueKind.I8), isStatic: false) { IsBesideObject = added };

    private sealed class Parts : IFieldRepository, IAddedFieldAccessorResolver
    {
        public MethodInstanceModel Accessor { get; } = SoleAllocatedTypeFixtures.Trivial().Method;

        public (CilOperation Operation, CliTypeIdentity Type) Asked { get; private set; }

        public FieldDefinitionModel GetField(EntityKey key) => key == Laid.Key ? Laid : key == Added.Key ? Added : throw new KeyNotFoundException();

        public MethodInstanceModel? Resolve(CilOperation operation, CliTypeIdentity type)
        {
            if (operation == CilOperation.LoadFieldToken) return null;
            Asked = (operation, type);
            return Accessor;
        }
    }
}
