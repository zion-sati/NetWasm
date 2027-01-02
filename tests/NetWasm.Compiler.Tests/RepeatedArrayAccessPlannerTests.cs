// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ArrayAccessTestSupport;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests;

public sealed class RepeatedArrayAccessPlannerTests
{
    [Theory]
    [InlineData("result = values[index] + values[index];", 1, 0)]
    [InlineData("result = values[index] + values[index + 1];", 0, 1)]
    [InlineData("result = values[index] + other[index];", 0, 0)]
    [InlineData("result = values[index]; index++; result += values[index];", 0, 1)]
    [InlineData("result = values[index]; values = other; result += values[index];", 0, 0)]
    [InlineData("result = values[index]; if (result > 0) result += values[0];", 0, 1)]
    [InlineData("if (index > 0) result = values[0]; result += values[1];", 0, 0)]
    // A dominating access to the same element of slots that keep their values
    // proves both checks; a slot stored once at entry keeps its value too.
    [InlineData("result = values[index]; if (result > 0) result += values[index];", 1, 0)]
    [InlineData("var local = other; var at = index - 1; result = local[at]; if (result >= 0) result += local[at] + local[0];", 1, 1)]
    [InlineData("result = values[index]; if (result > 0) index = 0; result += values[index];", 0, 1)]
    [InlineData("result = values[index] + values[index]; Touch(ref values);", 0, 0)]
    [InlineData("result = values[index]; Touch(ref index); result += values[index];", 0, 0)]
    [InlineData("result = values[index] + values[index]; Assign(ref values);", 1, 0)]
    [InlineData("result = values[index]; Assign(ref index); result += values[index];", 0, 1)]
    // The index already on the stack keeps the value it had before the store.
    [InlineData("index = index + (index = 1); result = values[index] + values[index];", 1, 0)]
    // The loop's induction proof, which covers array locals, is kept beside the repeated access.
    // The loop scales what it has before each element, so it is no fold for a bulk call or vectors.
    [InlineData("var local = values; for (var i = 0; i < local.Length; i++) result = result * 3 + local[i]; result += other[index] + other[index];", 2, 0)]
    // Protected blocks: an access in a try repeats one before it there; the catch may follow a failed check, so the
    // access after the try repeats nothing; and a finally's copy on the normal path repeats the try's access, while the
    // fault handler, entered from wherever the try throws (its loop branching back to its first block), repeats nothing.
    [InlineData("try { result = values[index]; result += values[index]; } catch (System.IndexOutOfRangeException) { result = -1; }", 1, 0)]
    [InlineData("try { result = values[index]; } catch (System.IndexOutOfRangeException) { result = -1; } result += values[index];", 0, 0)]
    [InlineData("try { result = values[index]; } finally { do { result += values[index]; } while (result < 0); }", 1, 0)]
    public void ProvesAccessesThatRepeatAnEarlierCheck(string statement, int checkedAccesses, int nonNull)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RepeatedArrayAccesses", $$"""
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Run(int count) => Probe(new int[count + 4], new int[count + 1], count);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(int[] values, int[] other, int index)
                {
                    var result = 0;
                    {{statement}}
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch<T>(ref T value) => Kept<T>.Write(ref value);

                // A variable given to this one comes back by value, so nothing takes its address.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Assign<T>(ref T value) => value = default!;

                private delegate void Writer<T>(ref T value);

                private static class Kept<T>
                {
                    internal static Writer<T> Write = Clear;

                    private static void Clear(ref T value) => value = default!;
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3,
            // The slot null check planner proves a repeated access's array non-null on its own; these counts are the
            // repeated access planner's. Strength reduction off: the loop would read its elements through a reference
            // the loop moves, leaving no element access for the induction proof.
            OptimizationOverrides: new(LoopUnrolling: ManagedLoopUnrolling.Disabled,
                NewObjectNullCheckElimination: ManagedNewObjectNullCheckElimination.Disabled,
                LoopStrengthReduction: ManagedLoopStrengthReduction.Disabled)));
        var proof = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body.ArrayBoundsProof;

        Assert.Equal(checkedAccesses, proof?.AccessOffsets.Count ?? 0);
        Assert.Equal(nonNull, proof?.NonNullOffsets.Count ?? 0);
    }

    // A method every call passes the same constant is specialized after the optimizer planned its proofs (constant
    // arguments reach instance methods since 0.14), and its rewritten body plans them again, so the inner loop's Av[i]
    // keeps its proven null check: before, the body kept a proof of its old instructions, which emission ignored, and
    // every inner iteration checked Av for null again (SpectralNorm 9% slower, FannkuchRedux 5%). An object nothing keeps is
    // replaced and its methods inlined into the one that makes it, which then holds the loop and its proofs.
    [Theory]
    [InlineData("(Kept = new Spectral()).Bench(100)", "MultiplyAv")]
    [InlineData("new Spectral().Bench(100)", "Run")]
    public void ConstantArgumentSpecializationKeepsTheArrayProofs(string bench, string holder)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("SpecializedArrayProofs", $$"""
            public static class EntryPoint
            {
                public static Spectral Kept;

                public static int Run(int count) => (int){{bench}};
            }

            public sealed class Spectral
            {
                public double Bench(int n)
                {
                    double[] u = new double[n], v = new double[n];
                    for (int i = 0; i < n; i++) u[i] = 1;
                    MultiplyAv(n, u, v);
                    return v[0];
                }

                double A(int i, int j) => 1.0 / ((i + j) * (i + j + 1) / 2 + i + 1);

                void MultiplyAv(int n, double[] v, double[] Av)
                {
                    for (int i = 0; i < n; i++)
                    {
                        Av[i] = 0;
                        for (int j = 0; j < n; j++) Av[i] += A(i, j) * v[j];
                    }
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3));
        var body = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == holder).Body;

        Assert.Contains(body.Instructions, instruction => instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: 100 } });
        var proof = Assert.IsType<ArrayBoundsProof>(body.ArrayBoundsProof);
        Assert.True(proof.Describes(body.Instructions, body.Locals, body.LocalSignatureTypes));
        // Av[i]'s address, in the loop as written and in each copy the unroller made of it: an earlier access to Av
        // proves it non-null, or an earlier access to Av[i] in the copy's block proves the whole access.
        var addresses = body.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadArrayElementAddress).ToArray();
        Assert.NotEmpty(addresses);
        Assert.All(addresses, address => Assert.True(proof.ProvesNonNull(address.Offset)));
    }

    // A rectangular access skips the check of each dimension whose index an
    // earlier access to the same array in the block checked against it, and its
    // null check after any earlier access; the store of `grid[j, k] = ... +
    // grid[j, k]` runs after the read it repeats. A native int index reaches the
    // access through a conversion to int32, whose result is no tracked index.
    [Theory]
    [InlineData("result = grid[i, k] + grid[j, k];", 1, 1)]
    [InlineData("result = grid[i, k] + grid[i, k];", 2, 1)]
    [InlineData("result = grid[i, k]; grid[j, k] = result + grid[j, k];", 3, 2)]
    [InlineData("result = grid[i, k] + other[i, k];", 0, 0)]
    [InlineData("result = grid[i, k] + grid[k, i];", 0, 1)]
    [InlineData("result = grid[i, k]; k++; result += grid[i, k];", 1, 1)]
    [InlineData("result = grid[i, k]; grid = other; result += grid[i, k];", 0, 0)]
    [InlineData("result = grid[i, k]; Touch(ref k); result += grid[i, k];", 1, 1)]
    [InlineData("result = grid[i, k]; if (result > 0) result += grid[i, k];", 0, 1)]
    [InlineData("result = cube[i, j, 0] + cube[i, 1, k] + cube[i, j, k];", 4, 2)]
    [InlineData("nint n = i; result = grid[n, k] + grid[n, k];", 1, 1)]
    public void ProvesRectangularDimensionsThatRepeatAnEarlierCheck(string statement, int dimensions, int nonNull)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RectangularAccesses", $$"""
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Run(int count) =>
                    // Indexes no call fixes, so Probe keeps its parameters rather than being specialized for constants.
                    Probe(new int[count + 4, count + 4], new int[count + 1, count + 1], new int[3, 3, 3], count % 3, count % 2, count % 2 + 1);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(int[,] grid, int[,] other, int[,,] cube, int i, int j, int k)
                {
                    var result = 0;
                    {{statement}}
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch<T>(ref T value) => Kept<T>.Write(ref value);

                // A variable given to this one comes back by value, so nothing takes its address.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Assign<T>(ref T value) => value = default!;

                private delegate void Writer<T>(ref T value);

                private static class Kept<T>
                {
                    internal static Writer<T> Write = Clear;

                    private static void Clear(ref T value) => value = default!;
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3,
            OptimizationOverrides: new(LoopUnrolling: ManagedLoopUnrolling.Disabled)));
        var proof = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body.ArrayBoundsProof;

        Assert.Equal(dimensions, proof?.CheckedDimensions.Count ?? 0);
        Assert.Equal(nonNull, proof?.NonNullOffsets.Count ?? 0);
    }

    // A field access or a callvirt proves its object non-null for the accesses
    // after it in the block, and for those its block dominates while the slot
    // keeps one reference; a field's own value is no slot, and `this` is
    // argument 0. Sum's first access is proven too, as every call of Sum is a
    // callvirt.
    [Theory]
    [InlineData("result = node.A + node.B;", 1)]
    [InlineData("result = node.A + other.B;", 0)]
    [InlineData("node.A = index; result = node.B;", 1)]
    [InlineData("result = node.A; if (index > 0) result += node.B;", 1)]
    [InlineData("if (index > 0) result = node.A; result += node.B;", 0)]
    [InlineData("result = node.A; node = other; result += node.B;", 0)]
    [InlineData("result = node.A + node.B; Touch(ref node);", 0)]
    [InlineData("result = node.A + node.B; Assign(ref node);", 1)]
    [InlineData("result = node.Next.A + node.Next.B;", 1)]
    [InlineData("result = node.Sum();", 3)]
    [InlineData("result = node.A + node.Size();", 1)]
    [InlineData("result = node.Size() + node.A;", 1)]
    [InlineData("result = other.Size() + node.A;", 0)]
    [InlineData("result = values[0] + node.A + values[1];", 1)]
    public void ProvesFieldAccessesOfAnObjectAlreadyAccessed(string statement, int nonNull)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RepeatedFieldAccesses", $$"""
            using System.Runtime.CompilerServices;

            public sealed class Node
            {
                public int A, B;
                public Node Next;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Sum() => A + B + Next.A;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Size() => A;
            }

            public static class EntryPoint
            {
                public static int Run(int count)
                {
                    // B is written so that its reads stay field reads (a field nothing writes folds to its default).
                    var node = new Node { A = count, B = count + 1, Next = new Node() };
                    // Probe's arguments may be null as far as the compiler can tell, so only an access proves one non-null.
                    var known = count >= 0;
                    return Probe(known ? node : null!, known ? node.Next : null!, known ? new int[count + 2] : null!, count);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(Node node, Node other, int[] values, int index)
                {
                    var result = 0;
                    {{statement}}
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch<T>(ref T value) => Kept<T>.Write(ref value);

                // A variable given to this one comes back by value, so nothing takes its address.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Assign<T>(ref T value) => value = default!;

                private delegate void Writer<T>(ref T value);

                private static class Kept<T>
                {
                    internal static Writer<T> Write = Clear;

                    private static void Clear(ref T value) => value = default!;
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3));
        var name = statement.Contains("Sum()") ? "Sum" : "Probe";
        var proof = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == name).Body.ArrayBoundsProof;

        Assert.Equal(nonNull, proof?.NonNullOffsets.Count ?? 0);
    }

    // A row of a jagged array, read from an array slot at a known index, is accessed as an array or object of its own
    // within the block: its second access repeats its first until a slot it names is stored or something may store
    // a reference to an array element. XposMatrix's swap checks each row and element once; an int store between
    // them stores no reference. A call on a row is proven by an earlier check of it and, as it may store any
    // reference, proves nothing after itself; a row already on the stack when its slot or a reference element is
    // stored is a row no later check proves; the rows of a slot whose address is taken anywhere are never tracked
    // (a ref local O3 forwards takes none, so the rows pass one to a call); an inlined generic store of a reference
    // and an access to a static whose class constructor may run there kill them, while a static of a type with no
    // initializer (EntryPoint) runs nothing.
    [Theory]
    [InlineData("result = x[i][j]; x[i][j] = x[j][i]; x[j][i] = result;", 4, 1)]
    [InlineData("result = x[i][j]; x[i][j] = result + 1;", 2, 0)]
    [InlineData("result = x[i][j]; x[i][j + 1] = result;", 1, 1)]
    [InlineData("result = x[0][j] + x[0][j];", 2, 0)]
    [InlineData("result = x[i][j]; values[0] = 3; x[i][j] = result;", 2, 0)]
    [InlineData("result = x[i][j]; rows[0] = values; x[i][j] = result;", 1, 0)]
    [InlineData("result = x[i][j]; Touch(ref values); x[i][j] = result;", 1, 0)]
    [InlineData("result = x[i][j]; j++; x[i][j] = result;", 1, 1)]
    [InlineData("result = x[i][j]; i++; x[i][j] = result;", 0, 1)]
    [InlineData("result = nodes[i].A + nodes[i].B;", 1, 1)]
    [InlineData("result = nodes[i].A; rows[0] = values; result += nodes[i].B;", 1, 0)]
    [InlineData("result = nodes[i].A + nodes[i].Size();", 1, 1)]
    [InlineData("result = nodes[i].Size() + nodes[i].A;", 1, 0)]
    [InlineData("result = shapes[i].Area() + shapes[i].Area();", 1, 0)]
    [InlineData("x[i][j] = (x[i] = values).Length + x[i][j];", 2, 0)]
    [InlineData("x[i][j] = (x = rows)[i][j] + x[i][j];", 0, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Touch(ref x);", 0, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Touch(ref i);", 0, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Touch(ref j);", 1, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Assign(ref x);", 2, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Assign(ref i);", 2, 0)]
    [InlineData("result = x[i][j] + x[i][j]; Assign(ref j);", 2, 0)]
    [InlineData("result = x[i][j]; Set(rows, 0, values); result += x[i][j];", 1, 0)]
    [InlineData("result = x[i][j]; Total = result; result += x[i][j];", 2, 0)]
    [InlineData("result = x[i][j]; Started.Total = result; result += x[i][j];", 1, 0)]
    public void ProvesRowAccessesThatRepeatAnEarlierCheck(string statement, int checkedAccesses, int nonNull)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RepeatedRowAccesses", $$"""
            using System.Runtime.CompilerServices;

            public sealed class Node
            {
                public int A, B;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Size() => A;
            }

            public class Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public virtual int Area() => 1;
            }

            public sealed class Square : Shape
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                public override int Area() => 4;
            }

            // Its constructor stores to another type's static, so it runs at the first access.
            public static class Started
            {
                public static int Total;

                static Started() => EntryPoint.Total = 1;
            }

            public static class EntryPoint
            {
                public static int Total;

                public static int Run(int count)
                {
                    var x = new int[count + 3][];
                    for (var r = 0; r < x.Length; r++) x[r] = new int[count + 3];
                    // B is written so that its reads stay field reads (a field nothing writes folds to its default).
                    var nodes = new[] { new Node { A = count, B = count + 1 }, new Node { B = 2 } };
                    return Probe(x, new int[count + 1][], new int[count + 1], nodes, new[] { new Shape(), new Square() }, count, count + 1);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(int[][] x, int[][] rows, int[] values, Node[] nodes, Shape[] shapes, int i, int j)
                {
                    var result = 0;
                    {{statement}}
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Touch<T>(ref T value) => Kept<T>.Write(ref value);

                // A variable given to this one comes back by value, so nothing takes its address.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Assign<T>(ref T value) => value = default!;

                private delegate void Writer<T>(ref T value);

                private static class Kept<T>
                {
                    internal static Writer<T> Write = Clear;

                    private static void Clear(ref T value) => value = default!;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static void Set<T>(T[] array, int index, T value) => array[index] = value;
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3,
            OptimizationOverrides: new(LoopUnrolling: ManagedLoopUnrolling.Disabled,
                NewObjectNullCheckElimination: ManagedNewObjectNullCheckElimination.Disabled)));
        var proof = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body.ArrayBoundsProof;

        Assert.Equal(checkedAccesses, proof?.AccessOffsets.Count ?? 0);
        Assert.Equal(nonNull, proof?.NonNullOffsets.Count ?? 0);
    }

    // A direct call checks nothing: it is proven only after an access of its
    // object that checked, and proves nothing after it. Delegates bind both
    // methods, so their this may be null.
    [Fact]
    public void ADirectCallIsProvenByAnEarlierCheckOfItsObjectAndProvesNothing()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("RepeatedCallReceivers", """
            using System;
            using System.Runtime.CompilerServices;

            public sealed class Node
            {
                public int A;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Size() => A;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int After() => A + Size();

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Before() => Size() + A;
            }

            public static class EntryPoint
            {
                public static int Run(int count)
                {
                    var node = new Node { A = count };
                    Func<int> after = node.After, before = node.Before;
                    return after() + before();
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3));
        ImmutableHashSet<int> NonNull(string name) => compilation.Program.Methods.Values
            .Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == name).Body.ArrayBoundsProof?.NonNullOffsets ?? [];
        var after = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "After").Body;

        Assert.Equal([after.Instructions.Single(instruction => instruction.Operation == CilOperation.Call).Offset],
            NonNull("After"));
        Assert.Empty(NonNull("Before"));
    }

    // In a method with a handler, an access in the try repeats one before it there; with elimination disabled, nothing does.
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    public void MethodsWithHandlersProveRepeatsAndDisabledEliminationKeepsEveryCheck(bool handler, bool disabled, int checkedAccesses)
    {
        using var assets = TestAssets.Create();
        var body = handler
            ? "try { return values[index] + values[index]; } catch (System.IndexOutOfRangeException) { return values.Length; }"
            : "return values[index] + values[index];";
        var assembly = assets.CompileOptimizedSource("RepeatedArrayHandlers", $$"""
            using System.Runtime.CompilerServices;

            public static class EntryPoint
            {
                public static int Run(int count) => Probe(new int[count + 4], count);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Probe(int[] values, int index)
                {
                    {{body}}
                }
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O3,
            // The slot null check planner proves the repeated access's array non-null on its own: these are the repeated
            // access planner's proofs.
            OptimizationOverrides: new(ArrayBoundsCheckElimination: disabled
                ? ManagedArrayBoundsCheckElimination.Disabled
                : ManagedArrayBoundsCheckElimination.Enabled,
                NewObjectNullCheckElimination: ManagedNewObjectNullCheckElimination.Disabled)));

        var proof = compilation.Program.Methods.Values.Single(m => m.Method.Definition.LoopTwinOf is null && m.Method.Definition.Name == "Probe").Body.ArrayBoundsProof;

        Assert.Equal(checkedAccesses, proof?.AccessOffsets.Count ?? 0);
        Assert.Empty(proof?.NonNullOffsets ?? []);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void MissingStackFactsEndWhatTheTrackedStackKnows(bool missing, int checkedAccesses)
    {
        var definition = new MethodDefinitionModel(
            new(ValidationTestData.Assembly, 0x06000001),
            new(ValidationTestData.Assembly, 0x02000001), "Reads", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.I4), 1);
        var element = new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(CliValueKind.I4));
        // values[index]; values[index];
        (CilOperation Operation, CilOperand Operand)[] operations =
        [
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadArgument, new CilOperand.Index(1)),
            (CilOperation.LoadArrayElement, element), (CilOperation.Pop, new CilOperand.None()),
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.LoadArgument, new CilOperand.Index(1)),
            (CilOperation.LoadArrayElement, element), (CilOperation.Pop, new CilOperand.None()),
            (CilOperation.Return, new CilOperand.None()),
        ];
        var body = new CilMethodBody(definition, 2, [],
            [.. operations.Select((operation, offset) =>
                new CilInstruction(offset, offset + 1, operation.Operation, operation.Operand))]);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var reference = CliValueKind.ManagedReference;
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [reference],
            [2] = [reference, CliValueKind.I4],
            [3] = [CliValueKind.I4],
            [4] = [],
            [5] = [reference],
            [6] = [reference, CliValueKind.I4],
            [7] = [CliValueKind.I4],
            [8] = [],
        };
        if (missing) stacks.Remove(5);
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.ToImmutableDictionary());

        var plan = Planner(new NoCalls()).Plan(flow);

        Assert.Equal(checkedAccesses, plan.Checked.Count);
    }

    // A call on a row is proven by an earlier check of the row, a field read here; the call itself, virtual or not,
    // proves nothing after itself, as the method it calls may store another reference, or null, in the row's element.
    [Theory]
    [InlineData("field", 1)]
    [InlineData("callvirt", 0)]
    [InlineData("call", 0)]
    public void ACallOnARowIsProvenOnlyByAnEarlierCheck(string first, int nonNull)
    {
        var definition = new MethodDefinitionModel(
            new(ValidationTestData.Assembly, 0x06000001),
            new(ValidationTestData.Assembly, 0x02000001), "Calls", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.I4), 1);
        var callee = new MethodDefinitionModel(
            new(ValidationTestData.Assembly, 0x06000002),
            new(ValidationTestData.Assembly, 0x02000002), "Touch", false,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        var method = new CilOperand.Entity(callee.Key);
        var reference = CliValueKind.ManagedReference;
        // x[i].F (popped), x[i].Touch() or a direct call of it; then x[i].Touch().
        (CilOperation Operation, CilOperand Operand, ImmutableArray<CliValueKind> After)[] access = first switch
        {
            "field" =>
            [
                (CilOperation.LoadField, new CilOperand.Entity(new(ValidationTestData.Assembly, 0x04000001)), [CliValueKind.I4]),
                (CilOperation.Pop, new CilOperand.None(), []),
            ],
            _ => [(first == "callvirt" ? CilOperation.CallVirtual : CilOperation.Call, method, [])],
        };
        (CilOperation Operation, CilOperand Operand, ImmutableArray<CliValueKind> After)[] operations =
        [
            (CilOperation.LoadArgument, new CilOperand.Index(0), [reference]),
            (CilOperation.LoadArgument, new CilOperand.Index(1), [reference, CliValueKind.I4]),
            (CilOperation.LoadArrayElementReference, new CilOperand.None(), [reference]),
            .. access,
            (CilOperation.LoadArgument, new CilOperand.Index(0), [reference]),
            (CilOperation.LoadArgument, new CilOperand.Index(1), [reference, CliValueKind.I4]),
            (CilOperation.LoadArrayElementReference, new CilOperand.None(), [reference]),
            (CilOperation.CallVirtual, method, []),
            (CilOperation.Return, new CilOperand.None(), []),
        ];
        var body = new CilMethodBody(definition, 2, [],
            [.. operations.Select((operation, offset) =>
                new CilInstruction(offset, offset + 1, operation.Operation, operation.Operand))]);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        // The stack before each instruction.
        var stacks = operations.Select((operation, offset) => (offset, stack: offset == 0 ? ImmutableArray<CliValueKind>.Empty : operations[offset - 1].After));
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty),
            stacks.ToImmutableDictionary(entry => entry.offset, entry => entry.stack));

        var plan = Planner(new OneCall(new MethodInstanceModel(callee, CliTypeIdentity.Named(ValidationTestData.Assembly,
            "Fixture", "Row", isValueType: false), [], callee.Signature))).Plan(flow);

        Assert.Equal(nonNull, plan.NonNull.Count);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        Assert.Throws<ArgumentNullException>(() => Planner(new NoCalls()).Plan(null!));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayAccessEliminator(null!, new Validator(),
            Planner(new NoCalls()), true));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayAccessEliminator(graphs, null!,
            Planner(new NoCalls()), true));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayAccessEliminator(graphs, new Validator(), null!, true));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayAccessEliminator(graphs, new Validator(),
            Planner(new NoCalls()), true).Rewrite(null!));
    }

    // The walk with scripted collaborators, over ldarg.0; ldarg.1; ldelem.ref; dup; call; stloc.0 | ldarga.1 (no stack
    // facts); pop; br 10 | ret (unreachable) | ldloc.0; pop; ret. The recorder takes every instruction and notes the
    // origins and facts it sees; the test marks facts at 2 and 5; the tracker sets the origins after each instruction.
    // Within an instruction: the recorder, then a store forgets its slot, then the tracker, then an instruction that
    // may store a reference element forgets the rows and the row origins (the call at 4). A missing entry stack clears
    // the origins and the rows only, and skips the rest for that instruction. Each block starts with nothing checked.
    [Fact]
    public void ThePlannerWalksEachReachableBlockInstructionByInstruction()
    {
        var reference = CliValueKind.ManagedReference;
        var body = Body(Ldarg(0), Ldarg(1), Op(CilOperation.LoadArrayElementReference), Op(CilOperation.Duplicate),
            Op(CilOperation.Call, new CilOperand.Entity(new(ValidationTestData.Assembly, 0x06000002))), Stloc(0),
            (CilOperation.LoadArgumentAddress, new CilOperand.Index(1)), Op(CilOperation.Pop), To(CilOperation.Branch, 10),
            Op(CilOperation.Return), Ldloc(0), Op(CilOperation.Pop), Op(CilOperation.Return));
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [reference],
            [2] = [reference, CliValueKind.I4],
            [3] = [reference],
            [4] = [reference, reference],
            [5] = [reference],
            [7] = [CliValueKind.ManagedAddress],
            [8] = [],
            [10] = [],
            [11] = [reference],
            [12] = [],
        };
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty), stacks.ToImmutableDictionary());
        var row = RowOf(Arg(0), From(Arg(1)));
        var script = new Script(new()
        {
            [0] = [From(Arg(0))],
            [1] = [From(Arg(0)), From(Arg(1))],
            [2] = [row],
            [3] = [row, row],
            [4] = [row],
            [5] = [From(Arg(0))],
            [7] = [],
            [8] = [],
            [10] = [From(Local(0))],
            [11] = [],
            [12] = [],
        }, static (offset, facts) =>
        {
            if (offset is 2 or 5) facts.CheckedRows.Add(RowOf(Arg(0), From(Arg(1))).Of!.Value);
            if (offset != 2) return;
            facts.CheckedReferences.Add(Arg(0));
            facts.CheckedReferences.Add(Local(0));
        });

        var plan = new RepeatedArrayAccessPlanner(script, Effects(), script, script, script, new AddressTakenVariableFinder()).Plan(flow);

        Assert.Equal(
        [
            "0@0  | ", "1@0 a0 | ", "2@0 a0 a1 | ", "3@0 a0[a1] | refs=a0,l0 rows=a0[a1]",
            "4@0 a0[a1] a0[a1] | refs=a0,l0 rows=a0[a1]", "5@0 ? | refs=a0,l0", "7@0 ? | refs=a0", "8@0  | refs=a0",
            "10@2  | ", "11@2 l0 | ", "12@2  | ",
        ], script.Seen);
        Assert.Equal([0, 1, 2, 3, 4, 5, 7, 8, 10, 11, 12], script.Tracked);
        Assert.Equal("a1", string.Join(" ", script.Exposed!.Select(Name)));
        Assert.Equal(1, script.Proofs);
        Assert.Equal([99], plan.Checked);
    }

    // ldarg.0; pop; ldarg.1; starg.0 (no stack facts); ldarg.0; pop; ret, with a0 checked at 1: an instruction without
    // stack facts is skipped whole, so the store at 3 does not forget a0 (and reaches neither recorder nor tracker).
    [Fact]
    public void AStoreWithoutStackFactsForgetsNothing()
    {
        var reference = CliValueKind.ManagedReference;
        var body = Body(Ldarg(0), Op(CilOperation.Pop), Ldarg(1), Starg(0), Ldarg(0), Op(CilOperation.Pop), Op(CilOperation.Return));
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [reference],
            [2] = [],
            [4] = [],
            [5] = [reference],
            [6] = [],
        };
        var flow = new ValidatedControlFlowGraph(graph,
            graph.Blocks.ToImmutableDictionary(block => block.Index, _ => ImmutableArray<CliValueKind>.Empty), stacks.ToImmutableDictionary());
        var script = new Script(new()
        {
            [0] = [From(Arg(0))],
            [1] = [],
            [2] = [From(Arg(1))],
            [4] = [From(Arg(0))],
            [5] = [],
            [6] = [],
        }, static (offset, facts) =>
        {
            if (offset == 1) facts.CheckedReferences.Add(Arg(0));
        });

        new RepeatedArrayAccessPlanner(script, Effects(), script, script, script, new AddressTakenVariableFinder()).Plan(flow);

        Assert.Equal(["0@0  | ", "1@0 a0 | ", "2@0  | refs=a0", "4@0  | refs=a0", "5@0 a0 | refs=a0", "6@0  | refs=a0"], script.Seen);
        Assert.Equal([0, 1, 2, 4, 5, 6], script.Tracked);
    }

    // The scripted collaborators: no stable slot; a recorder for every operation, noting what it sees and marking what
    // the test says; a tracker that sets the origins after each instruction; a prover that proves offset 99.
    private sealed class Script(Dictionary<int, ArrayAccessOrigin[]> after, Action<int, ArrayAccessFacts> mark) :
        IStableSlotFinder, IArrayAccessOriginTracker, IArrayAccessRecorderResolver, IArrayAccessRecorder, IDominatedAccessProver
    {
        public List<string> Seen { get; } = [];
        public List<int> Tracked { get; } = [];
        public HashSet<Slot>? Exposed { get; private set; }
        public int Proofs { get; private set; }

        public ImmutableArray<CilOperation> Operations => [];

        public HashSet<Slot> Find(ControlFlowGraph graph, HashSet<Slot> exposed)
        {
            Exposed = exposed;
            return [];
        }

        public IArrayAccessRecorder? Resolve(CilOperation operation) => this;

        public void Record(ArrayAccessSite site, ArrayAccessFacts facts)
        {
            Assert.Equal(site.Stack.Length, site.Origins.Count);
            var seen = Describe(facts).Split(' ').Where(static part => part.StartsWith("refs=", StringComparison.Ordinal) ||
                part.StartsWith("rows=", StringComparison.Ordinal));
            Seen.Add($"{site.Instruction.Offset}@{site.Block} {string.Join(" ", site.Origins.Select(Name))} | {string.Join(" ", seen)}");
            mark(site.Instruction.Offset, facts);
        }

        public void Track(CilInstruction instruction, List<ArrayAccessOrigin> origins)
        {
            Tracked.Add(instruction.Offset);
            origins.Clear();
            origins.AddRange(after[instruction.Offset]);
        }

        public void Prove(ControlFlowGraph graph, ArrayAccessFacts facts)
        {
            Proofs++;
            facts.CheckedAccesses.Add(99);
        }
    }

    // The planner as the eliminator's factory composes it.
    private static RepeatedArrayAccessPlanner Planner(ICalledMethodResolver calledMethods)
    {
        var ranks = new RectangularRankFinder();
        return new(new StableSlotFinder(), Effects(), new ArrayAccessOriginTracker(ranks, NoVersionMarks.Instance),
            new ArrayAccessRecorderRegistry(
            [
                new ElementAccessRecorder(), new RectangularAccessRecorder(ranks), new FieldReceiverRecorder(),
                new CallReceiverRecorder(calledMethods),
            ]),
            new DominatedAccessProver(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())), new AddressTakenVariableFinder());
    }

    private static FieldLoadEffectsFactory Effects() =>
        new(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, new NoFields(), new FieldStorageClassifier(), FieldStoreFixtures.Places(new NoTypes(), new NoFields()),
            FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder());

    private sealed class NoCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }

    private sealed class OneCall(MethodInstanceModel method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operation is CilOperation.Call or CilOperation.CallVirtual ? method : null;
    }

    private sealed class NoTypes : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException();
    }

    private sealed class NoFields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
    }

    private sealed class Validator : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => throw new NotSupportedException();
    }
}
