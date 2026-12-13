// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The receiver flow follows a location across by-reference variables: an out or ref parameter, a ref local, a
// by-reference return, a dispatched call's by-reference argument, an address carried across a branch. Each call below
// receives its shapes through one of them, and its result type names the site in the report. Where the flow does not
// see (a method without an IL body, an element's address) the call stays top. The audit checks every receiver at run
// time, so a location the flow narrowed wrongly fails the run.
public sealed class ReceiverFlowByReferenceCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        public interface IVisitor<T> { T Circle(); T Square(); T Triangle(); }
        public interface IShape { T Accept<T>(IVisitor<T> visitor); }
        public abstract class Shape : IShape { public abstract T Accept<T>(IVisitor<T> visitor); }
        public sealed class Blob : IShape { public T Accept<T>(IVisitor<T> visitor) => visitor.Triangle(); }
        public sealed class Circle : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Circle(); }
        public sealed class Square : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Square(); }
        public sealed class Triangle : Shape { public override T Accept<T>(IVisitor<T> visitor) => visitor.Triangle(); }
        public sealed class R<TTag> { public readonly int Value; public R(int value) { Value = value; } }
        public sealed class Visitor<TTag> : IVisitor<R<TTag>>
        {
            public R<TTag> Circle() => new(1);
            public R<TTag> Square() => new(2);
            public R<TTag> Triangle() => new(3);
        }
        public sealed class TryGetValue; public sealed class OutChain; public sealed class GenericRef;
        public sealed class Interface; public sealed class Virtual; public sealed class StoreThroughRefReturn;
        public sealed class Ternary; public sealed class Bodiless; public sealed class ElementAddress;
        public sealed class AddressComparison; public sealed class StoreThroughBodiless; public sealed class ThrowExpression;
        public sealed class EscapedAddress; public sealed class BoundaryRefReturn; public sealed class DispatchedRefReturn;
        public sealed class UnfollowedInvoke;
        public delegate void Refill(ref Shape shape);

        public abstract class Slots { public abstract ref Shape Slot(); }
        public sealed class CircleSlots : Slots { private Shape _shape = new Circle(); public override ref Shape Slot() => ref _shape; }
        public sealed class SquareSlots : Slots { private Shape _shape = new Square(); public override ref Shape Slot() => ref _shape; }
        public static unsafe class Pointers
        {
            [MethodImpl(MethodImplOptions.NoInlining)] public static delegate*<ref Shape> Escaped() => &Store.Escaped;
        }

        public ref struct Holder
        {
            public ref Shape Target;
            public Holder(ref Shape target) { Target = ref target; }
        }

        public interface IMaker { void Make(out Shape shape); }
        public sealed class TriangleMaker : IMaker { public void Make(out Shape shape) => shape = new Triangle(); }
        public sealed class SquareMaker : IMaker { public void Make(out Shape shape) => shape = new Square(); }
        public class Filler { public virtual void Fill(ref Shape shape) => shape = new Triangle(); }
        public sealed class SquareFiller : Filler { public override void Fill(ref Shape shape) => shape = new Square(); }

        public static class Store
        {
            private static Shape s_shape = new Circle();
            private static Shape s_compared = new Circle();
            private static Shape s_escaped = new Circle();
            public static IShape Blob = new Blob();
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Make(out Shape shape) => shape = new Circle();
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Forward(out Shape shape) => Make(out shape);
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Swap<T>(ref T target, T value) => target = value;
            [MethodImpl(MethodImplOptions.NoInlining)] public static ref Shape Field() => ref s_shape;
            [MethodImpl(MethodImplOptions.NoInlining)] public static Shape Read() => s_shape;
            [MethodImpl(MethodImplOptions.NoInlining)] public static ref Shape Pick(Shape[] shapes) => ref shapes[0];
            [MethodImpl(MethodImplOptions.NoInlining)] public static ref Shape Compared() => ref s_compared;
            [MethodImpl(MethodImplOptions.NoInlining)] public static Shape ReadCompared() => s_compared;
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Set(ref Shape target, Shape value) => target = value;
            [MethodImpl(MethodImplOptions.NoInlining)] public static ref Shape Escaped() => ref s_escaped;
            [MethodImpl(MethodImplOptions.NoInlining)] public static Shape ReadEscaped() => s_escaped;
            [MethodImpl(MethodImplOptions.NoInlining)] public static void Refill(ref Shape shape) => shape = new Triangle();
            [MethodImpl(MethodImplOptions.NoInlining)] public static void WriteThrough(Holder holder) => holder.Target = new Square();
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Choose(int input, out Shape shape) => shape = input > 0 ? new Circle() : new Square();
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var total = 0;
                var shapes = new Shape[] { new Circle(), new Triangle(), new Square() };
                var dictionary = new Dictionary<int, Shape> { [1] = new Circle() };
                dictionary.TryGetValue(input, out var found);
                total += found!.Accept(new Visitor<TryGetValue>()).Value;
                Store.Forward(out var forwarded);
                total += forwarded.Accept(new Visitor<OutChain>()).Value;
                Shape swapped = new Triangle();
                Store.Swap(ref swapped, new Square());
                total += swapped.Accept(new Visitor<GenericRef>()).Value;
                IMaker maker = input > 0 ? new TriangleMaker() : new SquareMaker();
                maker.Make(out var made);
                total += made.Accept(new Visitor<Interface>()).Value;
                Filler filler = input > 0 ? new SquareFiller() : new Filler();
                Shape filled = null!;
                filler.Fill(ref filled);
                total += filled.Accept(new Visitor<Virtual>()).Value;
                ref var field = ref Store.Field();
                field = new Triangle();
                total += Store.Read().Accept(new Visitor<StoreThroughRefReturn>()).Value;
                Store.Choose(input, out var chosen);
                total += chosen.Accept(new Visitor<Ternary>()).Value;
                object boxed = new Circle();
                total += Unsafe.As<object, Shape>(ref boxed).Accept(new Visitor<Bodiless>()).Value;
                total += Store.Pick(shapes).Accept(new Visitor<ElementAddress>()).Value;
                if (Unsafe.AreSame(ref Store.Compared(), ref Store.Field())) total += 100;
                total += Store.ReadCompared().Accept(new Visitor<AddressComparison>()).Value;
                object asTarget = new Circle();
                Unsafe.As<object, Shape>(ref asTarget) = new Square();
                total += ((Shape)asTarget).Accept(new Visitor<StoreThroughBodiless>()).Value;
                Shape thrown = new Circle();
                Store.Set(ref thrown, input > 0 ? new Square() : throw new InvalidOperationException());
                total += thrown.Accept(new Visitor<ThrowExpression>()).Value;
                Shape escaped = new Circle();
                Store.WriteThrough(new Holder(ref escaped));
                IShape escapedView = escaped;
                total += escapedView.Accept(new Visitor<EscapedAddress>()).Value;
                unsafe { if (Pointers.Escaped() == null) total += 100; }
                total += Store.ReadEscaped().Accept(new Visitor<BoundaryRefReturn>()).Value;
                Slots slots = input > 0 ? new CircleSlots() : new SquareSlots();
                slots.Slot() = new Triangle();
                total += slots.Slot().Accept(new Visitor<DispatchedRefReturn>()).Value;
                object boxedRefill = (Refill)Store.Refill;
                Shape refilled = new Circle();
                Unsafe.As<object, Refill>(ref boxedRefill)(ref refilled);
                total += refilled.Accept(new Visitor<UnfollowedInvoke>()).Value;
                return total;
            }
        }
        """;

    // Each site's (precise, targets): what the flow follows narrows the call to the shapes stored there.
    public static TheoryData<string, bool, int, FinalWasmOptimization> Sites()
    {
        var expected = new (string Tag, bool Precise, int Targets)[]
        {
            // Dictionary<,>.TryGetValue: a ref local from FindValue's by-reference return of an entry's field, stored
            // through the out parameter (Unsafe.IsNullRef compares the address; a miss returns Unsafe.NullRef's).
            ("TryGetValue", true, 1),
            // An out parameter passed on to a second callee.
            ("OutChain", true, 1),
            // A ref through a generic method: the local's own Triangle and the Square stored through it.
            ("GenericRef", true, 2),
            // An interface callee with two implementations storing different types.
            ("Interface", true, 2),
            // A virtual callee whose override stores another type (the local starts null).
            ("Virtual", true, 2),
            // A store through a by-reference return reaches the field it points at.
            ("StoreThroughRefReturn", true, 2),
            // An out parameter loaded before a branch and stored after it.
            ("Ternary", true, 2),
            // Unsafe.As has no IL body: what its location holds may be anything of its type.
            ("Bodiless", false, 3),
            // An element's address is not followed.
            ("ElementAddress", false, 3),
            // Unsafe.AreSame, lowered to a comparison of the two addresses before the flow, lets neither escape.
            ("AddressComparison", true, 1),
            // A store through the location Unsafe.As<object, Shape> returns reaches the object local, and As stores
            // nothing itself: the local holds the Circle and the Square stored through it.
            ("StoreThroughBodiless", true, 2),
            // The argument's address stays on the stack across the conditional; the throw's block ends with it there
            // and passes it nowhere, so it does not escape.
            ("ThrowExpression", true, 2),
            // A ref field takes the address and another method stores through it: the address escapes, and the local
            // takes any Shape (not any IShape, which would admit Blob).
            ("EscapedAddress", false, 3),
            // A method whose address escapes (a function pointer) is called with anything, so what its by-reference
            // return points at may be stored anything of its type.
            ("BoundaryRefReturn", false, 3),
            // A store through a dispatched call's by-reference return is not followed: each target's returned location
            // may hold anything of its type.
            ("DispatchedRefReturn", false, 3),
            // A delegate the flow does not follow (it came through Unsafe.As) may store anything through its
            // by-reference argument.
            ("UnfollowedInvoke", false, 3),
        };
        var data = new TheoryData<string, bool, int, FinalWasmOptimization>();
        foreach (var optimization in new[] { FinalWasmOptimization.O1, FinalWasmOptimization.Oz })
        {
            foreach (var (tag, precise, targets) in expected) data.Add(tag, precise, targets, optimization);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void ACallsReceiversFollowTheirLocation(string site, bool precise, int targets, FinalWasmOptimization optimization)
    {
        var report = Report(optimization);
        Assert.True(report.TryGetValue(site, out var found), $"no generic virtual site for {site}");
        Assert.True((precise, targets) == (found.Precise, found.Targets),
            $"{site}: expected ({precise}, {targets}), found ({found.Precise}, {found.Targets}) {found.Detail}");
    }

    private static readonly Dictionary<FinalWasmOptimization, Dictionary<string, (bool Precise, int Targets, string Detail)>> s_reports = [];
    private static readonly object Gate = new();

    // One audited compile per level serves its cases; the run itself checks every receiver.
    private static Dictionary<string, (bool Precise, int Targets, string Detail)> Report(FinalWasmOptimization optimization)
    {
        lock (Gate)
        {
            if (s_reports.TryGetValue(optimization, out var cached)) return cached;
            using var assets = TestAssets.Create();
            var assembly = assets.CompileUnsafeSource("ReceiverFlowByReferenceFixture", Source);
            var trace = Path.Combine(assets.Directory, "receiver-flow.jsonl");
            var result = NetWasmCompiler.Compile(new CompilerOptions(
                assembly, [assets.CoreLib], "EntryPoint", "Run", [], DiagnosticTracePath: trace, Optimization: optimization)
            {
                ReceiverFlowAudit = true,
            });
            // Circle 1, Circle 1, Square 2, Triangle 3, Square 2, Triangle 3, Circle 1, Circle 1, Circle 1, then
            // Circle 1, Square 2, Square 2, Square 2, then Circle 1, Triangle 3, Triangle 3.
            Assert.Equal(29, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1,
                WasmTarget.Wasm32, result.StaticDataEnd));
            using var document = JsonDocument.Parse(File.ReadAllText(trace + ".passes/03-receiver-flow.json"));
            var report = document.RootElement.GetProperty("genericVirtualSites").EnumerateArray()
                .Select(static site => (Declaration: site.GetProperty("declaration").GetString()!,
                    Precise: site.GetProperty("precise").GetBoolean(), Targets: site.GetProperty("targetsByFlow").GetInt32(),
                    Detail: $"cause {site.GetProperty("cause")}, receivers {site.GetProperty("receivers")}"))
                .Where(static site => site.Declaration.Contains("::", System.StringComparison.Ordinal) &&
                    site.Declaration.Contains("R`1<[ReceiverFlowByReferenceFixture]", System.StringComparison.Ordinal))
                .ToDictionary(static site => Tag(site.Declaration), static site => (site.Precise, site.Targets, site.Detail));
            s_reports.Add(optimization, report);
            return report;
        }
    }

    private static string Tag(string declaration)
    {
        const string marker = "R`1<[ReceiverFlowByReferenceFixture]";
        var start = declaration.LastIndexOf(marker, System.StringComparison.Ordinal) + marker.Length;
        return declaration[start..declaration.IndexOf('>', start)];
    }
}
