// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Loops as C# compiles them, at every level that reuses field reads: a static bound, a type test of a static and a
// field read the test proves safe leave the loop, while a read a call in the loop may change stays in it. At O3, each
// rule that keeps a read in its loop: a store to the field, a store of a struct or a number over memory a ref reads as
// a number, a read only some iterations make (its object known not null too), a receiver nothing ahead found not null,
// a receiver declared as another type than the field's, a static whose initializer has not run; and the reads those
// rules leave free: a bound read through a ref across a reference's store, a class's field across a struct's store.
// Those rows compile without loop unrolling, which would copy the read the loop keeps.
public sealed class LoopInvariantReadHoisterShapeTests
{
    public static TheoryData<FinalWasmOptimization> Levels() => [FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void ACastLoopReadsItsStaticsAndTestsTheTypeOnce(FinalWasmOptimization optimization) =>
        Assert.Empty(ReadsInLoops(Probe("""
            bool res = false;
            for (int i = 0; i < InnerIterationCount; i++) res = myClass1 is IMyInterface1;
            return res ? 1 : 0;
            """, optimization)));

    [Theory]
    [MemberData(nameof(Levels))]
    public void AFieldTheTestReadsProvesTheBodysReadOfTheSameObject(FinalWasmOptimization optimization) =>
        Assert.Empty(ReadsInLoops(Probe("""
            int sum = 0;
            for (int i = 0; i < holder.Count; i++) sum += holder.Value;
            return sum;
            """, optimization)));

    [Theory]
    [MemberData(nameof(Levels))]
    public void ACallInTheLoopKeepsTheStaticReadInIt(FinalWasmOptimization optimization) =>
        Assert.Contains(CilOperation.LoadStaticField, ReadsInLoops(Probe("""
            int calls = 0;
            for (int i = 0; i < InnerIterationCount; i++) calls += Touch();
            return calls;
            """, optimization)));

    [Theory]
    [InlineData("int sum = 0; for (int i = 0; i < holder.Count; i++) { sum += holder.Value; holder.Value = i; } return sum;")]
    [InlineData("int n = 0; for (int i = 0; i < r.A; i++) { pairs[0] = p; n++; } return n;")]
    [InlineData("int n = 0; for (int i = 0; i < r.A; i++) { ints[0] = i; n++; } return n;")]
    [InlineData("int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) sum += other.Value; } return sum;")]
    [InlineData("int sum = 0; for (int i = 0; i < count; i++) sum += other.Value; return sum;")]
    [InlineData("int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) sum += holder.Value; } return sum;")]
    [InlineData("int sum = 0; for (int i = 0; i < derived.Count; i++) sum += derived.Value; return sum;")]
    public void ReadsTheLoopMayChangeOrThatMayNotRunStayInIt(string statement) =>
        Assert.Single(ReadsInLoops(Probe(statement, FinalWasmOptimization.O3, unroll: false)), static read => read == CilOperation.LoadField);

    // A row of a jagged array, at an index the loop never changes, leaves a loop whose test passes on entry (Array2's
    // copy); a loop that may store a reference to an element, itself or through a call, keeps it, as does one whose test
    // may fail on entry, where the row may not exist.
    [Theory]
    [InlineData("int sum = 0; for (int k = 0; k < 5; k++) sum += rows[1][k]; return sum;", false)]
    [InlineData("int sum = 0; for (int k = 0; k < 5; k++) { sum += rows[1][k]; if (k == 2) rows[1] = ints; } return sum;", true)]
    [InlineData("int sum = 0; for (int k = 0; k < 5; k++) { sum += rows[1][k]; if (k == 2) Replace(rows, ints); } return sum;", true)]
    [InlineData("int sum = 0; for (int k = 0; k < count; k++) sum += rows[1][k]; return sum;", true)]
    public void ARowOfAJaggedArrayLeavesOnlyALoopThatCannotChangeOrSkipIt(string statement, bool kept) =>
        Assert.Equal(kept, ReadsInLoops(Probe(statement, FinalWasmOptimization.O3, unroll: false), CilOperation.LoadArrayElementReference) > 0);

    [Fact]
    public void AStaticWhoseInitializerAnIterationMayRunStaysInTheLoop() =>
        Assert.Contains(CilOperation.LoadStaticField, ReadsInLoops(Probe(
            "int sum = 0; for (int i = 0; i < count; i++) sum += Lazier.Value; return sum;", FinalWasmOptimization.O3,
            unroll: false)));

    [Theory]
    [InlineData("int n = 0; for (int i = 0; i < r.A; i++) { rows[0] = ints; n++; } return n;")]
    [InlineData("int n = 0; for (int i = 0; i < holder.Count; i++) { pairs[0] = p; n++; } return n;")]
    public void ReadsNoStoreInTheLoopReachesLeaveIt(string statement) =>
        Assert.DoesNotContain(CilOperation.LoadField, ReadsInLoops(Probe(statement, FinalWasmOptimization.O3, unroll: false)));

    // Shapes of the values a loop computes and of the code around them, with the reads each leaves in its loop: a long
    // constant and conversions, a shift, a float's or a double's constant beside a read, a branch, a conditional throw or
    // return, a try in the body or around the loop, a rethrow and a filter (its type test reads the exception), a
    // struct-typed read, an addressed field, a generic instantiation's field, a static whose initializer runs after a
    // read in the condition or in the body, two reads a division joins, the same read twice, a read only one arm of a
    // conditional makes, and a condition that can throw before its read, which may then never run. A foreach over a list, whose
    // MoveNext is inlined into the test, reads the list's fields once, unless the loop may change the list; such a loop has
    // two versions, and each keeps its reads. A call or store on a path that leaves the
    // loop (a break, a return, a throw caught outside it) changes nothing the loop reads again; one on a path that goes
    // on (a continue, an exception caught in the loop, a test that may break or go on) keeps every read. An inner loop moves a read through a slot an
    // outer loop's moved read found not null to its own entry, which is in the outer loop, and keeps one through a slot
    // no loop around it read. A loop's facts end with it: a later loop, or one in the other arm of a conditional, keeps a
    // read through a slot only an earlier loop's moved read found not null. The later loop is versioned on the slot's
    // null test, and each version keeps its read; where the slot is never null, as no caller passes a null, the version
    // for one is left out. Reads in both tests of a nest move ahead of the outer loop, and the inner loop leaves them
    // there.
    [Theory]
    [InlineData("long", "")]
    [InlineData("shift", "")]
    [InlineData("int-of-long", "")]
    [InlineData("float", "")]
    [InlineData("double", "")]
    [InlineData("branch", "")]
    [InlineData("throw", "")]
    [InlineData("throw-null", "")]
    [InlineData("return", "")]
    [InlineData("try-finally", "")]
    [InlineData("rethrow", "")]
    [InlineData("filter", "isinst")]
    [InlineData("loop-in-try", "")]
    [InlineData("struct-read", "Inner")]
    [InlineData("addressed", "Value")]
    [InlineData("generic", "")]
    [InlineData("init-in-test", "Count,Value")]
    [InlineData("init-in-body", "Count,Value")]
    [InlineData("division", "")]
    [InlineData("twice", "")]
    [InlineData("ternary", "Value")]
    [InlineData("nested", "Count,Value")]
    [InlineData("nested-unproven", "Count,Value,Value")]
    [InlineData("nested-tests", "")]
    [InlineData("sequential", "Value")]
    [InlineData("sequential-null", "Value,Value")]
    [InlineData("other-arm", "Value")]
    [InlineData("call-then-break", "")]
    [InlineData("call-then-return", "")]
    [InlineData("store-then-throw", "")]
    [InlineData("caught-in-loop", "Count,Value")]
    [InlineData("call-then-continue", "Count,Value")]
    [InlineData("call-then-break-test", "Count,Value")]
    [InlineData("throwing-test", "Count")]
    [InlineData("throw-past-a-read-in-the-test", "")]
    [InlineData("list", "")]
    [InlineData("list-counted", "")]
    [InlineData("list-changed", "_items,_items,_size,_size,_version,_version")]
    [InlineData("claimed-static", "Value")]
    [InlineData("exposed-pointer", "isinst")]
    [InlineData("overwrite-order", "A")]
    [InlineData("slot-store", "Count,Value")]
    [InlineData("value-type-test", "isinst")]
    public void EachShapeKeepsOnlyTheReadsItMust(string shape, string kept) =>
        Assert.Equal(kept, KeptReads(Shapes[shape]));

    private static readonly Dictionary<string, string> Shapes = new()
    {
        ["long"] = "long s = 0; for (int i = 0; i < holder.Count; i++) s += holder.Value * 0x100000000L; return (int)(s >> 32);",
        ["shift"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) sum += holder.Value << 2; return sum;",
        ["int-of-long"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) sum += (int)holder.Big; return sum;",
        ["float"] = "float f = 0; for (int i = 0; i < holder.Count; i++) f += holder.Value * 2.5f; return (int)f;",
        ["double"] = "double d = 0; for (int i = 0; i < holder.Count; i++) d += holder.Value * 2.5; return (int)d;",
        ["branch"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) sum += 1; else sum += 2; sum += holder.Value; } return sum;",
        ["throw"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i > 1000000) throw new System.InvalidOperationException(); sum += holder.Value; } return sum;",
        ["throw-null"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i > 1000000) throw null!; sum += holder.Value; } return sum;",
        ["return"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == 1000000) return sum; sum += holder.Value; } return sum;",
        ["try-finally"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { try { sum += holder.Value; } finally { sum++; } } return sum;",
        ["rethrow"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { try { sum += 10 / (count - i + 1); } catch (System.DivideByZeroException) { throw; } sum += holder.Value; } return sum;",
        ["filter"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { try { sum += 10 / (count - i + 1); } catch (System.DivideByZeroException) when (count > 5) { sum--; } sum += holder.Value; } return sum;",
        ["loop-in-try"] = "int sum = 0; try { for (int i = 0; i < holder.Count; i++) sum += holder.Value; } finally { sum++; } return sum;",
        ["struct-read"] = "Pair q = default; for (int i = 0; i < holder.Count; i++) q = holder.Inner; return q.A;",
        ["addressed"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) sum += holder.Value; ref int v = ref holder.Value; v++; return sum;",
        ["generic"] = "int sum = 0; for (int i = 0; i < box.Count; i++) sum += box.Value; return sum;",
        ["init-in-test"] = "int sum = 0; for (int i = 0; i < holder.Count + Lazier.Value; i++) sum++; return sum;",
        ["init-in-body"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) sum += Lazier.Value; return sum;",
        ["division"] = "int sum = 0; for (int i = 0; i < holder.Count / other.Count; i++) sum++; return sum;",
        ["twice"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { sum += holder.Value; sum ^= holder.Value; } return sum;",
        ["ternary"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) sum += i == count ? holder.Value : 1; return sum;",
        ["nested"] = "int sum = 0; for (int j = 0; j < holder.Count; j++) for (int i = 0; i < other.Count; i++) sum += holder.Value; return sum;",
        ["nested-unproven"] = "int sum = 0; for (int j = 0; j < count; j++) for (int i = 0; i < other.Count; i++) sum += holder.Value; return sum;",
        ["nested-tests"] = "int sum = 0; for (int j = 0; j < holder.Count; j++) for (int i = 0; i < holder.Value; i++) sum += i; return sum;",
        ["sequential"] = "int sum = 0; for (int j = 0; j < holder.Count; j++) sum += j; if (count > 3) holder = other; for (int i = 0; i < count; i++) sum += holder.Value; return sum;",
        ["sequential-null"] = "int sum = 0; for (int j = 0; j < holder.Count; j++) sum += j; if (count > 3) holder = count > 5 ? null : other; for (int i = 0; i < count; i++) sum += holder.Value; return sum;",
        ["other-arm"] = "int sum = 0; if (count > 3) { for (int j = 0; j < holder.Count; j++) sum += j; } else { for (int i = 0; i < count; i++) sum += holder.Value; } return sum;",
        ["call-then-break"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) { Touch(); break; } sum += holder.Value; } return sum;",
        ["call-then-return"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) return Touch(); sum += holder.Value; } return sum;",
        ["store-then-throw"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) { holder.Value = 9; throw null!; } sum += holder.Value; } return sum;",
        ["caught-in-loop"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { try { if (i == count) throw new System.InvalidOperationException(); } catch (System.InvalidOperationException) { } sum += holder.Value; } return sum;",
        ["call-then-continue"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { if (i == count) { Touch(); continue; } sum += holder.Value; } return sum;",
        ["call-then-break-test"] = "int sum = 0; for (int i = 0; i < holder.Count; i++) { Touch(); if (i == count) break; sum += holder.Value; } return sum;",
        // The outer loop moves its test, which runs Lazier's initializer first, and the inner test's read of the same
        // static; the inner loop still moves its own read, which the outer loop's store keeps in the outer loop.
        ["claimed-static"] = "int sum = 0; for (int j = 0; j < Lazier.Value + holder.Count; j++) { for (int i = 0; i < Lazier.Value; i++) sum += holder.Value; holder.Value = j; } return sum;",
        // A store through a pointer that may point at o changes o, which a type test reads without reading a field.
        ["exposed-pointer"] = "object o = holder, q = other; ref object ro = ref (count > 5 ? ref o : ref q); int sum = 0; for (int i = 0; i < count; i++) { if (o is Holder) sum++; ro = box; } return sum + (q is Holder ? 1 : 0);",
        // A struct's whole store, then a primitive's: the struct's, the earlier kind, may change r.A.
        ["overwrite-order"] = "int n = 0; for (int i = 0; i < r.A; i++) { pairs[0] = p; ints[0] = i; n++; } return n;",
        // The loop stores the slot its reads go through.
        ["slot-store"] = "Holder h = holder; int sum = 0; for (int i = 0; i < h.Count; i++) { sum += h.Value; h = other; } return sum;",
        // A test for a value type pushes a box, which the loop keeps.
        ["value-type-test"] = "object o = count > 5 ? count : myClass1; int sum = 0; for (int i = 0; i < count; i++) { if (o is int) sum++; } return sum;",
        ["throwing-test"] = "int sum = 0; for (int i = 0; i < (count > 0 ? holder.Count : throw new System.InvalidOperationException()); i++) sum++; return sum;",
        ["throw-past-a-read-in-the-test"] = "int sum = 0; for (int i = 0; i < holder.Count && i < (i < 1000000 ? holder.Value : throw null!); i++) sum++; return sum;",
        ["list"] = "int sum = 0; foreach (var number in numbers) sum += number; return sum;",
        ["list-counted"] = "int sum = 0; foreach (var number in numbers) { if (number == count) sum++; } return sum;",
        ["list-changed"] = "int sum = 0; foreach (var number in numbers) { if (number == count) Touch(); sum += number; } return sum;",
    };

    // The hoisters run once before the array loop passes as well as after them, so a loop copying one row of a jagged
    // array into another (Array2's inner loop) reads both rows once, and the copy pass then copies the row in bulk; run
    // only after those passes, they left an element copy that reloads both rows every iteration. Bulk copies run at
    // O1 to O3; Oz keeps the loop.
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ACopyBetweenRowsOfAJaggedArrayRunsInBulk(FinalWasmOptimization optimization)
    {
        var body = Probe("for (int k = 0; k < 64; k++) rows[0][k] = rows[1][k]; return rows[0][2];", optimization, unroll: false);

        Assert.Contains(body.Instructions, static instruction => instruction.Operation == CilOperation.Call &&
            instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Copy" or "CopyInBounds" } method &&
            method.Value.DeclaringType.FullName == "System.Runtime.CompilerServices.ArrayLoops");
        Assert.Equal(0, ReadsInLoops(body, CilOperation.LoadArrayElementReference));
    }

    // The reads and type tests between a backward branch's target and the branch.
    // The instructions of the operation the loops make, counted once for each loop around them.
    private static int ReadsInLoops(CilMethodBody body, CilOperation operation) =>
        ReadsInLoops(body, candidate => candidate == operation).Count;

    private static List<CilOperation> ReadsInLoops(CilMethodBody body) =>
        ReadsInLoops(body, static operation => operation is CilOperation.LoadStaticField or CilOperation.LoadField or CilOperation.IsInstance);

    private static List<CilOperation> ReadsInLoops(CilMethodBody body, Func<CilOperation, bool> read)
    {
        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var reads = new List<CilOperation>();
        for (var branch = 0; branch < instructions.Length; branch++)
        {
            if (instructions[branch].Operand is not CilOperand.BranchTarget { Offset: var offset } ||
                indices[offset] is var target && target > branch)
            {
                continue;
            }
            reads.AddRange(instructions.Skip(target).Take(branch - target + 1).Select(static instruction => instruction.Operation).Where(read));
        }
        return reads;
    }

    // Each read a loop keeps at O3 without unrolling, by its field's name, or isinst for a type test, sorted.
    private static string KeptReads(string statement)
    {
        var (body, fields) = Compiled(statement, FinalWasmOptimization.O3, unroll: false);
        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var reads = new List<string>();
        for (var branch = 0; branch < instructions.Length; branch++)
        {
            if (instructions[branch].Operand is not CilOperand.BranchTarget { Offset: var offset } ||
                indices[offset] is var target && target > branch)
            {
                continue;
            }
            reads.AddRange(instructions.Skip(target).Take(branch - target + 1).Select(instruction => instruction switch
            {
                { Operation: CilOperation.IsInstance } => "isinst",
                { Operation: CilOperation.LoadField or CilOperation.LoadStaticField, Operand: CilOperand.Entity { Key: var key } } =>
                    fields[key.MetadataToken],
                { Operation: CilOperation.LoadField or CilOperation.LoadStaticField, Operand: CilOperand.FieldInstance { Value: var field } } =>
                    field.Definition.Name,
                _ => null,
            }).OfType<string>());
        }
        return string.Join(",", reads.Order(StringComparer.Ordinal));
    }

    private static CilMethodBody Probe(string statement, FinalWasmOptimization optimization, bool unroll = true) =>
        Compiled(statement, optimization, unroll).Body;

    // The probe's body, and the names of the fields its assembly defines by their tokens.
    private static (CilMethodBody Body, Dictionary<int, string> Fields) Compiled(string statement, FinalWasmOptimization optimization,
        bool unroll)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("LoopInvariantReads", $$"""
            using System.Runtime.CompilerServices;

            public interface IMyInterface1 { }

            public sealed class MyClass1 : IMyInterface1 { }

            public sealed class Holder
            {
                public int Count;
                public int Value;
                public long Big;
                public Pair Inner;
            }

            public sealed class Box<T>
            {
                public int Count;
                public T Value;
            }

            public class Base
            {
                public int Count;
                public int Value;
            }

            public sealed class Derived : Base { }

            public static class Lazier
            {
                public static int Value;

                static Lazier()
                {
                    EntryPoint.InnerIterationCount++;
                    Value = 9;
                }
            }

            public struct Pair
            {
                public int A;
                public int B;
            }

            public static class EntryPoint
            {
                public static int InnerIterationCount = 100;
                public static object myClass1 = new MyClass1();
                public static System.Collections.Generic.List<int> numbers = [1, 2, 3];

                public static int Run(int count)
                {
                    InnerIterationCount = count;
                    var pairs = new[] { new Pair { A = count } };
                    return Probe(new Holder { Count = count, Value = 3, Big = 7 }, new Holder { Count = 1, Value = 4 }, count,
                        ref pairs[0], pairs[0], pairs, new[] { count }, new Derived { Count = count, Value = 5 },
                        new Box<int> { Count = count, Value = 6 }, new[] { new[] { 1, 2, 3, 4, 5 }, new[] { 6, 7, 8, 9, count } });
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Replace(int[][] rows, int[] row) => rows[1] = row;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Touch()
                {
                    InnerIterationCount--;
                    return 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(Holder holder, Holder other, int count, ref Pair r, Pair p, Pair[] pairs, int[] ints,
                    Derived derived, Box<int> box, int[][] rows)
                {
                    {{statement}}
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization,
            OptimizationOverrides: unroll ? null : new(LoopUnrolling: ManagedLoopUnrolling.Disabled)));
        using var stream = File.OpenRead(assembly);
        using var image = new PEReader(stream);
        var metadata = image.GetMetadataReader();
        return (compilation.Program.Methods.Values
                .Single(method => method.Method.Definition.LoopTwinOf is null && method.Method.Definition.Name == "Probe").Body,
            metadata.FieldDefinitions.ToDictionary(static handle => MetadataTokens.GetToken(handle),
                handle => metadata.GetString(metadata.GetFieldDefinition(handle).Name)));
    }
}
