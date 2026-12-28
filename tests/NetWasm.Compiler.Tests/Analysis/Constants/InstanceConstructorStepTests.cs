// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// An instance constructor's own instructions, read one at a time into a block's reading in the walk's last pass; what
// it leaves to the walk.
public sealed class InstanceConstructorStepTests
{
    private static readonly EntityKey OwnType = new(Assembly, 0x02000001);
    private static readonly EntityKey BaseType = new(Assembly, 0x02000002);
    private static readonly FieldDefinitionModel Own = new(new(Assembly, 0x04000010), OwnType, "own", CliValueKind.ManagedReference, false);
    private static readonly FieldDefinitionModel Inherited =
        new(new(Assembly, 0x04000011), BaseType, "inherited", CliValueKind.ManagedReference, false);
    private static readonly MethodInstanceModel Chained = Method(2, returns: Void, isStatic: false, name: ".ctor");
    private static readonly MethodInstanceModel Instance = Method(3, returns: Void, isStatic: false);
    private static readonly MethodInstanceModel Escape = Method(4, returns: Void, parameters: [Object]);
    private static readonly MethodInstanceModel BaseConstructor = Constructor(CliTypeIdentity.Named(Assembly, "Fixture", "Base", false), BaseType);
    private static readonly MethodInstanceModel ObjectConstructor =
        Constructor(Object, new(new AssemblyIdentity("System.Private.CoreLib"), 0x02000001));

    [Fact]
    public void ArgumentZeroIsTheObject()
    {
        var (reading, _) = Reading();
        Assert.True(Step().Read(Instruction(CilOperation.LoadArgument, new CilOperand.Index(0)), null, reading));
        Assert.True(Step().Read(Instruction(CilOperation.LoadArgument, new CilOperand.Index(1)), null, reading));
        Assert.Equal([ConstructorValue.This, ConstructorValue.Other], reading.Stack);
    }

    [Fact]
    public void ALocalHoldsWhatWasStoredInIt()
    {
        var (reading, _) = Reading([ConstructorValue.This]);
        Assert.True(Step().Read(Instruction(CilOperation.StoreLocal, new CilOperand.Index(1)), null, reading));
        Assert.Empty(reading.Stack);
        Assert.True(Step().Read(Instruction(CilOperation.LoadLocal, new CilOperand.Index(1)), null, reading));
        Assert.True(Step().Read(Instruction(CilOperation.LoadLocal, new CilOperand.Index(0)), null, reading));
        Assert.Equal([ConstructorValue.This, ConstructorValue.Other], reading.Stack);
    }

    // A local given what may be the object is one the walk gives to every handler.
    [Fact]
    public void ALocalGivenWhatMayBeTheObjectIsSpilled()
    {
        var (reading, _) = Reading([ConstructorValue.Other, ConstructorValue.MaybeThis, ConstructorValue.This]);
        foreach (var local in new[] { 1, 0, 0 }) Step().Read(Instruction(CilOperation.StoreLocal, new CilOperand.Index(local)), null, reading);
        Assert.Equal([ConstructorValue.Other, ConstructorValue.This], reading.Locals);
        Assert.Equal([1, 0], reading.SpilledLocals);
        Assert.Empty(reading.Stack);
    }

    // The address of a local that may hold the object shows it; another local's does not.
    [Fact]
    public void TheAddressOfALocalHoldingTheObjectShowsIt()
    {
        var (reading, failures) = Reading();
        Assert.True(Step().Read(Instruction(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), null, reading));
        Assert.False(reading.Escaped);
        reading.Locals[1] = ConstructorValue.MaybeThis;
        Assert.True(Step().Read(Instruction(CilOperation.LoadLocalAddress, new CilOperand.Index(1)), null, reading));
        Assert.True(reading.Escaped);
        Assert.Equal([true, true], failures);
        Assert.Equal([ConstructorValue.Other, ConstructorValue.Other], reading.Stack);
    }

    [Fact]
    public void AStoreThroughTheObjectSetsTheFieldAndStoringTheObjectShowsIt()
    {
        var (reading, _) = Reading([ConstructorValue.Other, ConstructorValue.Other, ConstructorValue.This, ConstructorValue.Other]);
        Assert.True(Step().Read(Store(Own), null, reading));
        Assert.Equal([true, false], reading.Stored);
        Assert.False(reading.Escaped);
        Assert.True(Step().Read(Store(Inherited), null, reading));
        Assert.Equal([true, false], reading.Stored);
        Assert.Empty(reading.Stack);
        var (shown, _) = Reading([ConstructorValue.Other, ConstructorValue.MaybeThis]);
        Step().Read(Store(Own), null, shown);
        Assert.True(shown.Escaped);
    }

    // A load through what may be the object before the field is set fails it; through anything else it does not.
    [Fact]
    public void ALoadThroughTheObjectBeforeTheStoreFailsTheField()
    {
        var (reading, failures) = Reading([ConstructorValue.Other]);
        Assert.True(Step().Read(Load(Own), null, reading));
        Assert.Equal([false, false], failures);
        reading.Stack[^1] = ConstructorValue.MaybeThis;
        Step().Read(Load(Own), null, reading);
        Assert.Equal([true, false], failures);
        Assert.Equal([ConstructorValue.Other], reading.Stack);
    }

    [Fact]
    public void AChainedConstructorSetsWhatItSetsAndShowsTheObjectUnlessItKeepsIt()
    {
        var (reading, _) = Reading([ConstructorValue.This]);
        Assert.True(Step(chained: _ => [Own.Key], keeps: _ => true).Read(Call(Chained), Chained, reading));
        Assert.Equal([true, false], reading.Stored);
        Assert.False(reading.Escaped);
        var (shown, _) = Reading([ConstructorValue.This]);
        Step(chained: _ => null, keeps: _ => false).Read(Call(Chained), Chained, shown);
        Assert.Equal([false, false], shown.Stored);
        Assert.True(shown.Escaped);
    }

    // A base constructor sets the fields its type and the bases of that declare; System.Object's keeps its object.
    [Fact]
    public void ABaseConstructorSetsTheInheritedFields()
    {
        var step = Step(keeps: _ => false);
        var (reading, _) = Reading([ConstructorValue.This, ConstructorValue.This]);
        Assert.True(step.Read(Call(ObjectConstructor), ObjectConstructor, reading));
        Assert.Equal([false, false], reading.Stored);
        Assert.False(reading.Escaped);
        step.Read(Call(BaseConstructor), BaseConstructor, reading);
        Assert.Equal([false, true], reading.Stored);
        Assert.True(reading.Escaped);
        var (kept, _) = Reading([ConstructorValue.This]);
        Step(keeps: _ => true).Read(Call(BaseConstructor), BaseConstructor, kept);
        Assert.False(kept.Escaped);
    }

    // Only a call (not callvirt) of a constructor on the object constructs it; passing the object to anything else
    // shows it.
    [Fact]
    public void PassingTheObjectToAnyOtherCallShowsIt()
    {
        var (reading, _) = Reading([ConstructorValue.Other]);
        Assert.True(Step().Read(Call(Escape), Escape, reading));
        Assert.False(reading.Escaped);
        foreach (var (operation, callee) in new[] { (CilOperation.Call, Escape), (CilOperation.CallVirtual, Chained), (CilOperation.Call, Instance) })
        {
            var (shown, _) = Reading([ConstructorValue.This]);
            Assert.True(Step(chained: _ => [Own.Key], keeps: _ => true).Read(Instruction(operation, new CilOperand.MethodInstance(callee)),
                callee, shown));
            Assert.True(shown.Escaped);
            Assert.Equal([false, false], shown.Stored);
        }
    }

    // A call that resolves to nothing, a static-field instruction and the walk's own instructions are left to the walk.
    [Fact]
    public void WhatItDoesNotReadIsLeftToTheWalk()
    {
        var (reading, _) = Reading([ConstructorValue.This]);
        Assert.False(Step().Read(Call(Escape), null, reading));
        Assert.False(Step().Read(Instruction(CilOperation.LoadStaticField, new CilOperand.FieldInstance(new(Own, Owner, Object))), null, reading));
        Assert.False(Step().Read(Instruction(CilOperation.Duplicate, new CilOperand.None()), null, reading));
        Assert.Equal([ConstructorValue.This], reading.Stack);
        Assert.False(reading.Escaped);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var (reading, _) = Reading();
        Assert.Throws<ArgumentNullException>(() => Step().Read(null!, null, reading));
        Assert.Throws<ArgumentNullException>(() => Step().Read(Instruction(CilOperation.Nop, new CilOperand.None()), null, null!));
    }

    private static InstanceConstructorStep Step(Func<MethodInstanceModel, ImmutableHashSet<EntityKey>?>? chained = null,
        Func<MethodInstanceModel, bool>? keeps = null) =>
        new(new BaseFields(), new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader(),
            chained ?? (_ => null), keeps ?? (_ => false));

    internal static (ConstructorBlockState Reading, bool[] Failures) Reading(ConstructorValue[]? stack = null)
    {
        var failures = new bool[2];
        return (new(Method(1, returns: Void, isStatic: false, name: ".ctor"), new Dictionary<EntityKey, int> { [Own.Key] = 0, [Inherited.Key] = 1 }, new bool[2], [.. stack ?? []],
            new ConstructorValue[2], failures), failures);
    }

    internal static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private static CilInstruction Call(MethodInstanceModel method) => Instruction(CilOperation.Call, new CilOperand.MethodInstance(method));

    private static CilInstruction Store(FieldDefinitionModel field) =>
        Instruction(CilOperation.StoreField, new CilOperand.FieldInstance(new(field, Owner, Object)));

    private static CilInstruction Load(FieldDefinitionModel field) =>
        Instruction(CilOperation.LoadField, new CilOperand.FieldInstance(new(field, Owner, Object)));

    private static MethodInstanceModel Constructor(CliTypeIdentity type, EntityKey owner)
    {
        var signature = new MethodSignatureModel(Void, []);
        return new(new MethodDefinitionModel(new(owner.Assembly, 0x06000100), owner, ".ctor", false, signature, 1), type, [], signature);
    }

    internal sealed class BaseFields : IBaseConstructedFieldReader
    {
        public IEnumerable<EntityKey> Read(MethodInstanceModel baseConstructor, IEnumerable<EntityKey> fields) =>
            baseConstructor == ObjectConstructor ? [] : fields.Where(static field => field == Inherited.Key);
    }
}
