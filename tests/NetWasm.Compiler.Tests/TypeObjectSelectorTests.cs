// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class TypeObjectSelectorTests : ITypeFinder, IObjectLayoutResolver, ITypeOperandResolver
{
    private static readonly EntityKey TypeKey = new(ValidationTestData.Assembly, 0x02000040);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(ValidationTestData.Assembly, "App", "Shape", isValueType: false);

    [Fact]
    public void AnOrdinaryProgramHasTheObjectOfEachTypeItNamesOnce()
    {
        var body = ValidationTestData.ManagedMethodBody(
        [
            new CilInstruction(0, 1, CilOperation.MaterializeType, new CilOperand.TypeIdentity(Int32)),
            new CilInstruction(1, 2, CilOperation.Pop, new CilOperand.None()),
            new CilInstruction(2, 3, CilOperation.MaterializeType, new CilOperand.TypeIdentity(Int32)),
            new CilInstruction(3, 4, CilOperation.Pop, new CilOperand.None()),
            new CilInstruction(4, 5, CilOperation.Return, new CilOperand.None()),
        ]);
        var program = ValidationTestData.Program() with
        {
            Methods = ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(body.Method.Definition.Key, body).ToProgramDictionary(),
        };

        Assert.Equal([new TypeObjectSubject(Int32.CanonicalName, 5)], new NamedTypeObjectSelector(program, this, this).Select());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AProgramThatTakesEditsHasTheObjectsOfItsTypesWhereItMakesAny(bool hasRuntimeType)
    {
        var state = new ManagedStaticDataBuildState();
        state.PendingTypeFacts.Add(new(Shape, null, 7));
        var types = new ManagedTypeLayouts(hasRuntimeType ? ImmutableDictionary<EntityKey, ObjectLayout>.Empty.Add(TypeKey, new(3, 16, [])) : [],
            [], [], [], new(), WasmTargetLayout.For(WasmTarget.Wasm32), 0, 0, 0, 0);

        Assert.Equal(hasRuntimeType ? [new TypeObjectSubject(Shape.CanonicalName, 7)] : [], new RegisteredTypeObjectSelector(this, types, state).Select());
    }

    [Fact]
    public void NeedsItsCollaborators()
    {
        var types = new ManagedTypeLayouts([], [], [], [], new(), WasmTargetLayout.For(WasmTarget.Wasm32), 0, 0, 0, 0);

        Assert.Throws<ArgumentNullException>("program", () => new NamedTypeObjectSelector(null!, this, this));
        Assert.Throws<ArgumentNullException>("objectLayouts", () => new NamedTypeObjectSelector(ValidationTestData.Program(), null!, this));
        Assert.Throws<ArgumentNullException>("typeOperands", () => new NamedTypeObjectSelector(ValidationTestData.Program(), this, null!));
        Assert.Throws<ArgumentNullException>("typeFinder", () => new RegisteredTypeObjectSelector(null!, types, new()));
        Assert.Throws<ArgumentNullException>("types", () => new RegisteredTypeObjectSelector(this, null!, new()));
        Assert.Throws<ArgumentNullException>("state", () => new RegisteredTypeObjectSelector(this, types, null!));
    }

    TypeDefinitionModel ITypeFinder.FindType(string fullName, string feature) => new(TypeKey, "System", "Type", false, [], []);

    ObjectLayout IObjectLayoutResolver.Resolve(EntityKey type) => throw new InvalidOperationException();

    ObjectLayout IObjectLayoutResolver.Resolve(CliTypeIdentity type) => new(5, 8, []);

    CliTypeIdentity ITypeOperandResolver.Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) =>
        ((CilOperand.TypeIdentity)instruction.Operand).Value;
}
