// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A field read again before anything could change it reads the first read's
// value, on every path that reaches it; a store to the field of any object, a
// call, a ref to the slot or the field, or a path without the first read keeps
// the read. A store through a slot, or to a static, is as good as a read when
// the field holds what was stored: not a byte, and not when the slot changed
// before the store took its object. Both arms of an if that store one field
// compute their values and store once where they meet.
public sealed class FieldLoadReuseTests
{
    [Theory]
    [InlineData("return a.X + a.X;", 1)]
    [InlineData("var r = a.X; a.X = 5; return r + a.X;", 1)]
    [InlineData("a.X = 5; return a.X;", 0)]
    [InlineData("a.X = 5; b.X = 6; return a.X;", 1)]
    [InlineData("a.X = 5; Touch(); return a.X;", 1)]
    [InlineData("a.X++; return a.X + a.X;", 1)]
    [InlineData("a.X = 5; a = b; return a.X;", 1)]
    [InlineData("if (c) a.X = 1; return a.X;", 1)]
    [InlineData("a.X = Id(a = b); return a.X;", 1)]
    [InlineData("n.B = 7; return n.B;", 1)]
    [InlineData("n.Next = a; return n.Next.X;", 1)]
    [InlineData("Holder.S = 4; return Holder.S;", 0)]
    [InlineData("var r = a.X; b.X = 3; return r + a.X;", 2)]
    [InlineData("var r = a.X; b.Y = 3; return r + a.X;", 1)]
    [InlineData("var r = a.X; Touch(); return r + a.X;", 2)]
    [InlineData("var r = a.X; if (c) r += a.Y; return r + a.X;", 1)]
    [InlineData("var r = 0; if (c) r = a.X; return r + a.X;", 2)]
    [InlineData("var r = a.X; a = b; return r + a.X;", 2)]
    // Math functions that cannot throw change no field: Sin inlines to CoreLib's call of the C library's sin, Sqrt stays.
    [InlineData("return (int)(a.X * System.Math.Sin(a.X)) + a.X;", 1)]
    [InlineData("return (int)System.Math.Sqrt(a.X) + a.X;", 1)]
    [InlineData("var r = a.X; Swap(ref a); return r + a.X;", 2)]
    [InlineData("ref var p = ref a.X; p = 3; return a.X + a.X;", 2)]
    [InlineData("return Holder.S + Holder.S;", 1)]
    [InlineData("var r = Holder.S; Holder.S = 4; return r + Holder.S;", 1)]
    // Holder has no type initializer, so its static store runs none and changes only its own static; Started's
    // initializer stores to another type's static, so its first access may change any field.
    [InlineData("var r = a.X; Holder.S = 4; return r + a.X;", 1)]
    [InlineData("var r = a.X; Started.S = 4; return r + a.X;", 2)]
    public void ReadsReuseOnlyUnchangedValues(string statement, int reads)
    {
        var body = Probe(statement, new());

        Assert.Equal(reads, body.Instructions.Count(static instruction =>
            instruction.Operation is CilOperation.LoadField or CilOperation.LoadStaticField &&
            instruction.Operand is CilOperand.Entity { Key.MetadataToken: 0x04000001 or 0x04000003 or 0x04000004 or 0x04000005 }));
    }

    // Protected blocks: a read in a try reuses one before it there; a handler begins knowing nothing, even when its loop
    // branches back to its first instruction; a leave out of a finally that is not copied (its handler holds a try) runs
    // the finally's store, which the graph's edge skips; and a filter, a funclet with locals of its own, keeps its reads.
    [Theory]
    [InlineData("try { return a.X + a.X; } catch (System.Exception) { return -1; }", 1)]
    [InlineData("var r = a.X; try { r += Next(); } catch (System.Exception) { return r + a.X; } return r;", 2)]
    [InlineData("var r = a.X; try { r++; } finally { try { a.X = 9; } catch (System.Exception) { } } return r + a.X;", 2)]
    [InlineData("var r = a.X; try { r += a.X; } catch (System.Exception) when (a.X + a.X == r) { return -1; } return r;", 3)]
    [InlineData("var r = a.X; try { r += Next(); } finally { do { r += a.X; } while (r < 50); } return r;", 3)]
    public void ReadsAroundProtectedBlocksReuseOnlyWhatEveryPathRead(string statement, int reads)
    {
        var body = Probe(statement, new());

        Assert.Equal(reads, body.Instructions.Count(static instruction =>
            instruction.Operation is CilOperation.LoadField or CilOperation.LoadStaticField &&
            instruction.Operand is CilOperand.Entity { Key.MetadataToken: 0x04000001 or 0x04000003 or 0x04000004 or 0x04000005 }));
    }

    // A do-while that starts with a read has it read once ahead of the loop where the loop keeps the value: not where a call
    // or a store to another object's field may change it, and not where the loop does something else first.
    [Theory]
    [InlineData("b.X = 3; var r = 0; do { r += a.X; } while (r < 50); return r;", 1, 0)]
    [InlineData("b.X = 3; var r = 0; do { a.X = a.X | r; r += 7; } while (r < 50); return r;", 1, 0)]
    [InlineData("b.X = 3; var r = 0; do { r += a.X; Touch(); } while (r < 50); return r;", 0, 1)]
    [InlineData("b.X = 3; var r = 0; do { r += a.X; b.X = r; } while (r < 50); return r;", 0, 1)]
    [InlineData("b.X = 3; var r = 0; do { b.Y = r; r += a.X; Touch(); } while (r < 50); return r;", 0, 1)]
    public void ALoopThatStartsWithAReadFindsItReadAlready(string statement, int ahead, int inside)
    {
        var code = Probe(statement, new()).Instructions;
        var start = code.Where(static instruction => instruction.Operand is CilOperand.BranchTarget target && target.Offset < instruction.Offset)
            .Min(static instruction => ((CilOperand.BranchTarget)instruction.Operand).Offset);
        var reads = code.Where(static instruction => instruction.Operation == CilOperation.LoadField &&
            instruction.Operand is CilOperand.Entity { Key.MetadataToken: 0x04000001 }).ToArray();

        Assert.Equal((ahead, inside), (reads.Count(read => read.Offset < start), reads.Count(read => read.Offset >= start)));
    }

    [Theory]
    [InlineData("if (c) a.X = 1; else a.X = 2; return 0;", 1)]
    [InlineData("if (a.X == 0) a.X = 16; else a.X--; return 0;", 1)]
    [InlineData("if (c) Holder.S = 1; else Holder.S = 2; return 0;", 1)]
    [InlineData("if (c) a.X = 1; else a.Y = 2; return 0;", 2)]
    [InlineData("if (c) a.X = 1; else b.X = 2; return 0;", 2)]
    [InlineData("if (c) a.X = Step(); else a.X = 2; return 0;", 2)]
    // Next always gives 7 and does nothing else, so its call goes ahead of this rule.
    [InlineData("if (c) a.X = Next(); else a.X = 2; return 0;", 1)]
    public void ArmsStoringOneFieldStoreOnce(string statement, int stores)
    {
        var body = Probe(statement, new());

        Assert.Equal(stores, body.Instructions.Count(static instruction =>
            instruction.Operation is CilOperation.StoreField or CilOperation.StoreStaticField));
    }

    [Fact]
    public void DisabledSettingsKeepEveryReadAndStore()
    {
        var body = Probe("if (a.X == 0) a.X = 16; else a.X--; return a.X + a.X;",
            new(FieldLoadReuse: ManagedFieldLoadReuse.Disabled, ConditionalStoreMerging: ManagedConditionalStoreMerging.Disabled));

        Assert.Equal(4, body.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadField));
        Assert.Equal(2, body.Instructions.Count(static instruction => instruction.Operation == CilOperation.StoreField));
    }

    // A static read the volatile prefix marks keeps its memory semantics, as a
    // volatile field's reads do, so the repeat reads the field again.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VolatilePrefixedStaticReadsAreNotReused(bool prefixed)
    {
        var field = new FieldDefinitionModel(new(ValidationTestData.Assembly, 0x04000001),
            new(ValidationTestData.Assembly, 0x02000001), "Flag", CliValueKind.I4, true);
        (CilOperation, CilOperand)[] read = prefixed
            ? [(CilOperation.Volatile, new CilOperand.None()), (CilOperation.LoadStaticField, new CilOperand.Entity(field.Key))]
            : [(CilOperation.LoadStaticField, new CilOperand.Entity(field.Key))];
        (CilOperation, CilOperand)[] code = [.. read, .. read, (CilOperation.Add, new CilOperand.None()), (CilOperation.Return, new CilOperand.None())];
        var body = new CilMethodBody(
            new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
                "Twice", true, MethodSignatureModel.Create(CliValueKind.I4), 1),
            2, [], [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Item1, instruction.Item2))]);

        var result = FieldLoadReuserFactory.Create(new ControlFlowGraphBuilderFactory().Create(), new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, new OneField(field), new FieldStorageClassifier(), FieldStoreFixtures.Places(new NoTypes(), new OneField(field)), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()), new FieldLoadKeyReader(FieldStoreFixtures.Containers(new NoTypes(), new OneField(field)), new FieldStorageClassifier()), new OneField(field),
                new FieldStoreOwnerFinder(new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(new NoCalls())))),
                new ExceptionalFlowFinder(), true)
            .Rewrite(body);

        Assert.Equal(prefixed ? 2 : 1, result.Instructions.Count(static instruction => instruction.Operation == CilOperation.LoadStaticField));
    }

    [Fact]
    public void AnOperandThatNamesNoFieldDescribesNone() =>
        Assert.Null(FieldOperand.Describe(new CilOperand.Index(0), new OneField(new(new(ValidationTestData.Assembly, 0x04000001),
            new(ValidationTestData.Assembly, 0x02000001), "Flag", CliValueKind.I4, true))));

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    // Statics only: no slot's field asks for its declaring type.
    private sealed class NoTypes : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException();
    }

    private sealed class OneField(FieldDefinitionModel field) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => key == field.Key ? field : throw new KeyNotFoundException();
    }

    private static CilMethodBody Probe(string statement, WasmOptimizationOverrides overrides)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FieldLoadReuse", $$"""
            using System.Runtime.CompilerServices;

            public sealed class Node
            {
                public int X;
                public int Y;
            }

            public static class Holder
            {
                public static int S;
            }

            public sealed class Narrow
            {
                public byte B;
                public Node Next;
            }

            public static class Started
            {
                public static int S;

                static Started() => Holder.S = 9;
            }

            public static class EntryPoint
            {
                // Holder.S is written, so its reads are field reads, not the default an unwritten field folds to.
                public static int Run(int count)
                {
                    Holder.S = count;
                    return Probe(new Node { X = count }, new Node(), count > 2, new Narrow());
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(Node a, Node b, bool c, Narrow n)
                {
                    {{statement}}
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch() { }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Next() => 7;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Step() => ++Holder.S;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Id(Node node) => 5;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Swap(ref Node node) => node = new Node { X = 9 };
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3,
            OptimizationOverrides: overrides));
        return compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body;
    }
}
