// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A constructor's `?? throw new ArgumentNullException()` goes where every caller passes what a call to methods that
// return no null gave it, as the console composes its writers: a factory's object through a local that crosses the
// blocks an inlined caching getter makes, a parameter passing it on, and a getter caching a virtual getter's object
// (`_streams ??= Current.Streams`). The whole-program levels drop the throw, and a program composed only so reaches no
// ArgumentNullException; O0 keeps it. A constructor that is really passed null keeps its throw everywhere and throws as
// desktop .NET does: a literal null, a local one arm stores null in, one a catch leaves null, one a finally stores null
// in, one passed on the edge where its test found it null, and one a loop's back edge brings null. None is inlined, so that
// each keeps a body to look in.
public sealed class NonNullReturnCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public abstract class Platform
        {
            public virtual Streams Streams => new Streams(1);
        }

        public sealed class HostPlatform : Platform
        {
            public override Streams Streams => new Streams(2);
        }

        public sealed class Streams
        {
            public Streams(int kind) => Kind = kind;
            public int Kind { get; }
        }

        public sealed class Awaiter
        {
            public int Ticks;
        }

        public sealed class Closer
        {
            private readonly Awaiter _awaiter;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Closer(Awaiter awaiter) => _awaiter = awaiter ?? throw new ArgumentNullException(nameof(awaiter));
            public int Close() => ++_awaiter.Ticks;
        }

        public sealed class Writer
        {
            private readonly Streams _streams;
            private readonly Closer _closer;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Writer(Streams streams, Closer closer)
            {
                _streams = streams ?? throw new ArgumentNullException(nameof(streams));
                _closer = closer ?? throw new ArgumentNullException(nameof(closer));
            }
            public int Write(int value) => value * 10 + _streams.Kind + _closer.Close() * 100;
        }

        public sealed class Checked
        {
            private readonly string _name;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Checked(string name) => _name = name ?? throw new ArgumentNullException(nameof(name));
            public int Length => _name.Length;
        }

        public sealed class Joined
        {
            private readonly object _value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Joined(object joined) => _value = joined ?? throw new ArgumentNullException(nameof(joined));
            public int Kind => _value is Awaiter ? 1 : 2;
        }

        public sealed class Caught
        {
            private readonly object _value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Caught(object caught) => _value = caught ?? throw new ArgumentNullException(nameof(caught));
            public int Kind => _value is Awaiter ? 3 : 4;
        }

        public sealed class Finally
        {
            private readonly object _value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Finally(object @finally) => _value = @finally ?? throw new ArgumentNullException(nameof(@finally));
            public int Kind => _value is Awaiter ? 5 : 6;
        }

        public sealed class Edge
        {
            private readonly string _value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Edge(string edge) => _value = edge ?? throw new ArgumentNullException(nameof(edge));
            public int Kind => _value.Length;
        }

        public sealed class Looped
        {
            private readonly object _value;
            [MethodImpl(MethodImplOptions.NoInlining)]
            public Looped(object looped) => _value = looped ?? throw new ArgumentNullException(nameof(looped));
            public int Kind => _value is Awaiter ? 7 : 8;
        }

        public static class EntryPoint
        {
            private static Platform _platform;
            private static Streams _streams;
            private static int s_touched;

            private static Platform Current => _platform ??= Create();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Platform Create() => new HostPlatform();

            private static Streams Shared => _streams ??= Current.Streams;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Awaiter CreateAwaiter() => new Awaiter();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Closer CreateCloser(Awaiter awaiter, bool flag) => flag ? new Closer(awaiter) : new Closer(awaiter);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Writer Compose(bool flag)
            {
                var awaiter = CreateAwaiter();
                return new Writer(Shared, CreateCloser(awaiter, flag));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Touch(int value) => s_touched += value;

            // Null is really passed to each constructor below on some input: their throws stay.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MaybeName(int input) => input % 2 == 0 ? null : "name" + input;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Make(int input) => input == 0 ? throw new InvalidOperationException() : new Awaiter();

            // One arm stores null in the local the arms meet with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int JoinedNull(int input)
            {
                object value = new Awaiter();
                if (input == 0) value = null;
                Touch(input);
                return new Joined(value).Kind;
            }

            // The catch leaves the local as it was before the try: null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CaughtNull(int input)
            {
                object value = null;
                try
                {
                    value = Make(input);
                }
                catch (InvalidOperationException)
                {
                }
                return new Caught(value).Kind;
            }

            // The finally runs between the try's leave and the construction; the try it holds keeps it a finally, not a copy
            // on the leave's way.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FinallyNull(int input)
            {
                object value = new Awaiter();
                try
                {
                    Touch(input);
                }
                finally
                {
                    try
                    {
                        Touch(input);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    if (input == 0) value = null;
                }
                return new Finally(value).Kind;
            }

            // Constructed only on the edge where the test found it null.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NullEdge(int input)
            {
                var value = MaybeName(input);
                if (value != null) return 3;
                return new Edge(value).Kind;
            }

            // The loop's back edge brings the null its body stored.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LoopNull(int input)
            {
                object value = new Awaiter();
                var total = 0;
                for (var index = 0; index < 2; index++)
                {
                    total += new Looped(value).Kind;
                    if (input == 0) value = null;
                }
                return total;
            }

            private static int Code(string name) => name switch
            {
                "name" => 11,
                "joined" => 12,
                "caught" => 13,
                "finally" => 14,
                "edge" => 15,
                "looped" => 16,
                _ => 99,
            };

            public static int Run(int input)
            {
                long total = Compose(input > 1).Write(input);
                try { total = total * 100 + new Checked(MaybeName(input)).Length; } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                try { total = total * 100 + JoinedNull(input); } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                try { total = total * 100 + CaughtNull(input); } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                try { total = total * 100 + FinallyNull(input); } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                try { total = total * 100 + NullEdge(input); } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                try { total = total * 100 + LoopNull(input); } catch (ArgumentNullException exception) { total = total * 100 + Code(exception.ParamName); }
                return (int)(total % 1_000_000_007);
            }
        }
        """;

    private const string ComposedSource = """
        using System;
        using System.Runtime.CompilerServices;

        public abstract class Platform
        {
            public virtual Streams Streams => new Streams(1);
        }

        public sealed class HostPlatform : Platform
        {
            public override Streams Streams => new Streams(2);
        }

        public sealed class Streams
        {
            public Streams(int kind) => Kind = kind;
            public int Kind { get; }
        }

        public sealed class Awaiter
        {
            public int Ticks;
        }

        public sealed class Closer
        {
            private readonly Awaiter _awaiter;
            public Closer(Awaiter awaiter) => _awaiter = awaiter ?? throw new ArgumentNullException(nameof(awaiter));
            public int Close() => ++_awaiter.Ticks;
        }

        public sealed class Writer
        {
            private readonly Streams _streams;
            private readonly Closer _closer;
            public Writer(Streams streams, Closer closer)
            {
                _streams = streams ?? throw new ArgumentNullException(nameof(streams));
                _closer = closer ?? throw new ArgumentNullException(nameof(closer));
            }
            public int Write(int value) => value * 10 + _streams.Kind + _closer.Close() * 100;
        }

        public static class EntryPoint
        {
            private static Platform _platform;
            private static Streams _streams;

            private static Platform Current => _platform ??= Create();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Platform Create() => new HostPlatform();

            private static Streams Shared => _streams ??= Current.Streams;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Awaiter CreateAwaiter() => new Awaiter();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Closer CreateCloser(Awaiter awaiter, bool flag) => flag ? new Closer(awaiter) : new Closer(awaiter);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Writer Compose(bool flag)
            {
                var awaiter = CreateAwaiter();
                return new Writer(Shared, CreateCloser(awaiter, flag));
            }

            public static int Run(int input) => Compose(input > 1).Write(input);
        }
        """;

    private const string StaticVirtualSource = """
        using System;
        using System.Runtime.CompilerServices;

        public sealed class Box
        {
            public readonly int Value;
            public Box(int value) => Value = value;
        }

        public sealed class Holder
        {
            private readonly Box _box;
            public Holder(Box box) => _box = box ?? throw new ArgumentNullException(nameof(box));
            public int Value => _box.Value;
        }

        public interface IFactory
        {
            static virtual Box Create(int value) => new Box(value);
        }

        public sealed class Defaulted : IFactory
        {
        }

        public sealed class Sometimes : IFactory
        {
            public static Box Create(int value) => value % 3 == 0 ? new Box(value + 1) : null;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Holder Make<T>(int value) where T : IFactory => new Holder(T.Create(value));

            public static int Run(int input)
            {
                var total = Make<Defaulted>(input).Value * 10;
                try { total += Make<Sometimes>(input).Value * 100 + 1000; }
                catch (ArgumentNullException exception) { total += exception.ParamName == "box" ? 7 : 9; }
                return total;
            }
        }
        """;

    // As desktop .NET computes them.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 212426739), (1, 102265964), (2, 102196744), (7, 101845964)];

    private static readonly (int Input, int Expected)[] ComposedCases = [(0, 102), (1, 112), (2, 122), (7, 172)];

    private static readonly (int Input, int Expected)[] StaticVirtualCases =
        [(0, 1100), (1, 17), (2, 27), (3, 1430), (7, 77)];

    private static readonly string[] PassedNull = ["Checked", "Joined", "Caught", "Finally", "Edge", "Looped"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AConstructorEveryCallerPassesAReturnedObjectKeepsNoNullThrow(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"NonNullReturns_{target}_{optimization}", Source, target, optimization);

        // O0 runs no whole-program reduction.
        var reduced = optimization != FinalWasmOptimization.O0;
        Assert.Equal(!reduced, ThrowsArgumentNull(result, "Closer"));
        Assert.Equal(!reduced, ThrowsArgumentNull(result, "Writer"));
        foreach (var type in PassedNull)
        {
            Assert.True(ThrowsArgumentNull(result, type), type);
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void AProgramComposedOfReturnedObjectsReachesNoArgumentNullException(FinalWasmOptimization optimization, bool reached)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"NonNullComposed_{optimization}", ComposedSource, WasmTarget.Wasm32, optimization);

        var types = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(reached, types.Contains("System.ArgumentNullException"));
        foreach (var (input, expected) in ComposedCases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
        }
    }

    // A call of a static virtual method through a type parameter runs the type argument's own method, which may return
    // null where the interface's default body makes an object: the constructor it passes the result to keeps its throw.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AStaticVirtualCallThroughATypeParameterIsNotKnownNonNull(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"NonNullStaticVirtual_{target}_{optimization}", StaticVirtualSource, target, optimization);

        Assert.True(ThrowsArgumentNull(result, "Holder"));
        foreach (var (input, expected) in StaticVirtualCases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static CompilationResult Compile(TestAssets assets, string name, string source, WasmTarget target,
        FinalWasmOptimization optimization) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileOptimizedSource(name, source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: optimization));

    // Whether the type's constructor can reach a new ArgumentNullException.
    private static bool ThrowsArgumentNull(CompilationResult result, string type)
    {
        var constructor = Assert.Single(result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .DistinctBy(static body => body.Method.CanonicalName),
            body => body.Method.DeclaringType.FullName == type && body.Method.Definition.Name == ".ctor");
        return constructor.Body.Instructions.Any(instruction =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var created } } &&
            created.DeclaringType.FullName == "System.ArgumentNullException" &&
            constructor.ControlFlow.InstructionEntryStacks.ContainsKey(instruction.Offset));
    }
}
