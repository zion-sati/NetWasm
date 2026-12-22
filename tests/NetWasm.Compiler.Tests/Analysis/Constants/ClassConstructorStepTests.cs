// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// A class constructor's own instructions, read one at a time into a block's reading in the walk's last pass; what it
// leaves to the walk.
public sealed class ClassConstructorStepTests
{
    private static readonly EntityKey OwnType = new(Assembly, 0x02000001);
    private static readonly EntityKey OtherType = new(Assembly, 0x02000002);
    private static readonly FieldDefinitionModel Own = new(new(Assembly, 0x04000010), OwnType, "own", CliValueKind.ManagedReference, true);
    private static readonly FieldDefinitionModel Second = new(new(Assembly, 0x04000011), OwnType, "second", CliValueKind.ManagedReference, true);
    private static readonly FieldDefinitionModel Foreign = new(new(Assembly, 0x04000012), OtherType, "foreign", CliValueKind.ManagedReference, true);
    private static readonly MethodInstanceModel Effect = Method(5, returns: Void, parameters: [Int32]);

    // The type's own statics run nothing: a store sets one, a load of one not set yet fails it.
    [Fact]
    public void ItsOwnStaticsAreStoredAndLoaded()
    {
        var (reading, failures) = Reading([ConstructorValue.Other]);
        Assert.True(Step().Read(Static(CilOperation.StoreStaticField, Own), null, reading));
        Assert.Equal([true, false], reading.Stored);
        Assert.Empty(reading.Stack);
        Assert.True(Step().Read(Static(CilOperation.LoadStaticField, Own), null, reading));
        Assert.True(Step().Read(Static(CilOperation.LoadStaticFieldAddress, Second), null, reading));
        Assert.Equal([false, true], failures);
        Assert.Equal([ConstructorValue.Other, ConstructorValue.Other], reading.Stack);
        Assert.False(reading.Escaped);
    }

    // Another type's static runs that type's class constructor first.
    [Fact]
    public void AnotherTypesStaticRunsOtherCodeFirst()
    {
        foreach (var operation in new[] { CilOperation.LoadStaticField, CilOperation.LoadStaticFieldAddress, CilOperation.StoreStaticField })
        {
            var (reading, failures) = Reading([ConstructorValue.Other]);
            Assert.True(Step().Read(Static(operation, Foreign), null, reading));
            Assert.True(reading.Escaped);
            Assert.Equal([true, true], failures);
        }
    }

    [Fact]
    public void AnyCallRunsOtherCodeFirst()
    {
        var (reading, failures) = Reading([ConstructorValue.Other]);
        Assert.True(Step().Read(InstanceConstructorStepTests.Instruction(CilOperation.Call, new CilOperand.MethodInstance(Effect)), Effect, reading));
        Assert.True(reading.Escaped);
        Assert.Equal([true, true], failures);
        Assert.Empty(reading.Stack);
    }

    // A call that resolves to nothing, an instance constructor's instructions and the walk's own are left to the walk.
    [Fact]
    public void WhatItDoesNotReadIsLeftToTheWalk()
    {
        var (reading, _) = Reading([ConstructorValue.Other]);
        Assert.False(Step().Read(InstanceConstructorStepTests.Instruction(CilOperation.Call, new CilOperand.MethodInstance(Effect)), null, reading));
        Assert.False(Step().Read(InstanceConstructorStepTests.Instruction(CilOperation.LoadArgument, new CilOperand.Index(0)), null, reading));
        Assert.False(Step().Read(InstanceConstructorStepTests.Instruction(CilOperation.StoreLocal, new CilOperand.Index(0)), null, reading));
        Assert.Equal([ConstructorValue.Other], reading.Stack);
        Assert.False(reading.Escaped);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var (reading, _) = Reading();
        Assert.Throws<ArgumentNullException>(() => Step().Read(null!, null, reading));
        Assert.Throws<ArgumentNullException>(() => Step().Read(Static(CilOperation.LoadStaticField, Own), null, null!));
    }

    private static ClassConstructorStep Step() => new(new Fields(), new ConstructorFieldAccessRecorder(), new ConstructorEscapeRecorder(new UnsetFieldFailer()), new ConstructorCallReader());

    private static CilInstruction Static(CilOperation operation, FieldDefinitionModel field) =>
        InstanceConstructorStepTests.Instruction(operation, new CilOperand.FieldInstance(new(field, Owner, Object)));

    private static (ConstructorBlockState Reading, bool[] Failures) Reading(ConstructorValue[]? stack = null)
    {
        var failures = new bool[2];
        return (new(OwnType, new Dictionary<EntityKey, int> { [Own.Key] = 0, [Second.Key] = 1 }, new bool[2], [.. stack ?? []],
            [], failures), failures);
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new[] { Own, Second, Foreign }.Single(field => field.Key == key);
    }
}
