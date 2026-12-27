// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Field load reuse costs what its method's instructions do, not its blocks times its fields: a method of N statics,
// each tested and read again before a call, as C# caches each lambda of an async method in a static of its own, reuses
// every repeat read, and allocates about twice as much for twice the statics and ten times as much for ten times.
// Seeding every block with every field made that 4x and 100x, and an async method with 2,000 awaited lambdas ran out
// of memory.
public sealed class FieldLoadReuseScalingTests
{
    [Fact]
    public void AllocationGrowsWithTheMethodNotItsBlocksTimesItsFields()
    {
        var small = Allocated(1_000);
        var large = Allocated(2_000);
        Assert.True(large < small * 3, $"1,000 statics: {small} bytes; 2,000: {large}");

        var largest = Allocated(10_000);
        Assert.True(largest < small * 15, $"1,000 statics: {small} bytes; 10,000: {largest}");
    }

    private static long Allocated(int statics)
    {
        var (body, fields) = TestedAndReadAgain(statics);
        var reuser = FieldLoadReuserFactory.Create(new ControlFlowGraphBuilderFactory().Create(), new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, fields, new FieldStorageClassifier(), FieldStoreFixtures.Places(new NoTypes(), fields), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()), new FieldLoadKeyReader(FieldStoreFixtures.Containers(new NoTypes(), fields), new FieldStorageClassifier()), fields,
            new FieldStoreOwnerFinder(new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(new NoCalls())))),
            new ExceptionalFlowFinder(), true);
        reuser.Rewrite(TestedAndReadAgain(2).Body);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = reuser.Rewrite(body);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(statics, result.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadStaticField));
        return allocated;
    }

    // For each static: `if (S) { _ = S; } Call();`, the static of one type as a lambda cache is.
    private static (CilMethodBody Body, Fields Fields) TestedAndReadAgain(int statics)
    {
        var fields = new Fields(statics);
        var code = new List<(CilOperation, CilOperand)>();
        for (var index = 0; index < statics; index++)
        {
            var field = new CilOperand.Entity(Fields.KeyOf(index));
            code.Add((CilOperation.LoadStaticField, field));
            code.Add((CilOperation.BranchIfFalse, new CilOperand.BranchTarget(code.Count + 3)));
            code.Add((CilOperation.LoadStaticField, field));
            code.Add((CilOperation.Pop, new CilOperand.None()));
            code.Add((CilOperation.Call, new CilOperand.Entity(new(ValidationTestData.Assembly, 0x06000002))));
        }
        code.Add((CilOperation.Return, new CilOperand.None()));
        var body = new CilMethodBody(
            new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
                "Lambdas", true, MethodSignatureModel.Create(CliValueKind.Void), 0),
            1, [], [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Item1, instruction.Item2))]);
        return (body, fields);
    }

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    // Statics only: no slot's field asks for its declaring type.
    private sealed class NoTypes : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException();
    }

    private sealed class Fields(int count) : IFieldRepository
    {
        private static readonly EntityKey Type = new(ValidationTestData.Assembly, 0x02000002);

        public static EntityKey KeyOf(int index) => new(ValidationTestData.Assembly, 0x04000001 + index);

        public FieldDefinitionModel GetField(EntityKey key) =>
            key.MetadataToken - 0x04000001 is var index && index >= 0 && index < count
                ? new(key, Type, $"S{index}", CliValueKind.I4, true)
                : throw new KeyNotFoundException();
    }
}
