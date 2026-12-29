// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Reads of a field of an object the method made. Each gives what desktop .NET reads, whether the compiler puts the value
// in or loads it: after another store, through a copy, once a slot the value came from changes, around loops and handlers,
// and once something else can reach the object.
public sealed class FreshFieldValueCompilationTests
{
    private static readonly string[] Cases =
    [
        "Constructed(5)", "Defaults()", "Narrow(300)", "NarrowConstant()", "Floats(1.1)", "Structs(7)",
        "StoredLater(4)", "StoredThroughCopy(4)", "StoredBeforeCopy(4)", "SlotChangedAfter(6)",
        "ArgumentChangedAfter(6)", "ArgumentAddressTaken(6)", "LocalAddressTaken(6)", "FieldAddressTaken(6)",
        "Joined(true)", "Joined(false)", "JoinedFields(true)", "JoinedFields(false)", "AliasOrNew(true)",
        "AliasOrNew(false)", "Loop(5)", "LoopOlder(5)", "LoopFieldGrows(5)", "LoopSlotGrows(5)", "LoopSwaps(5)",
        "Escapes(3)", "EscapesToField(3)", "EscapesToArray(3)", "EscapesInObject(3)", "EscapesByConstructor(3)",
        "Nested(3)", "NestedChanged(3)", "NestedReplaced(3)", "SelfReference(3)", "HandlerReads(0)", "HandlerReads(1)",
        "FinallyWrites(3)", "FinallyWritesSlot(3)", "FinallyInLoop(4)", "ThrownBetween(0)", "ThrownBetween(2)",
        "FilterWrites(0)", "FilterWrites(2)", "SideEffect(3)", "Explicit(0x01020304)", "Inherited(3)", "Hidden(3)",
        "GenericInt(3)", "GenericString(3)", "Null()", "Chosen(1)", "Chosen(2)", "EnumerateOnce(4)",
        "StoredChoice(1)", "StoredChoice(4)", "StoredChoiceOfTwo(4)", "StoredChoiceOfTwo(5)", "StoredReferenceChoice(1)",
        "StoredReferenceChoice(2)", "StoredSmaller(1)", "StoredSmaller(9)",
        "StoredUnequalChoice(1)", "StoredUnequalChoice(4)", "StoredByIdentity(true)", "StoredByIdentity(false)",
        "StoredByDifference(true)", "StoredByDifference(false)",
        "EnumerateTwice(4)", "EnumerateNested(4)", "EnumerateSecondAfterFirst(4)", "EnumerateBroken(4)",
        "EnumerateShared(4)", "EnumerateLinq(4)", "EnumerateLinqTwice(4)", "EnumerateYield(4)",
        "EnumerateYieldTwice(4)", "VolatileField(3)", "Exchanged(3)", "InLambda(3)", "Swapped(3)",
        "CoalescedReceiver(3)", "ReadBeforeWrite(3)", "WriteInArgument(3)", "BoolField(true)", "BoolField(false)",
        "CharField('x')", "LongField(1L << 40)", "EnumField(Color.Green)", "ManyFields(3)", "Recursion(4)",
        "ObjectSlotFirst(new Thing(3))", "ObjectSlotFirstNew(3)", "ObjectSlotFirstOverride(3)", "ObjectSlotFirstSealed(3)",
        "InterfaceSlotFirstNew(3)", "InterfaceSlotFirstOverride(3)", "InterfaceSlotFirstSealed(3)",
        "ReinterpretedLocal(3)", "ReinterpretedArgument(new LoudThing(3))",
    ];

    private static readonly string Source = $$"""
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public enum Color : byte { Red, Green, Blue }

        public class Point
        {
            public int X; public int Y; public Point Next;
            public Point(int x, int y) { X = x; Y = y; }
        }

        public class Kept
        {
            public static Point Last; public static int Calls;
            public int Number;
            public Point Inner;
            public Kept(int number) { Number = number; }
            public Kept(int number, Point inner) { Number = number; Inner = inner; }
        }

        public class Kinds
        {
            public byte Small; public short Middle; public float Single; public double Double; public long Long; public bool Flag;
            public char Letter; public Color Shade; public Pair Pair; public string Text; public sbyte Signed;
            public Kinds() { }
            public Kinds(int value) { Small = (byte)value; Middle = (short)value; Signed = unchecked((sbyte)value); }
            public Kinds(double value) { Single = (float)value; Double = value; }
            public Kinds(bool flag) { Flag = flag; }
            public Kinds(char letter) { Letter = letter; }
            public Kinds(long value) { Long = value; }
            public Kinds(Color shade) { Shade = shade; }
            public Kinds(Pair pair) { Pair = pair; }
        }

        public interface IThing { int Get(); }
        public class Thing : IThing { public int Value; public Thing(int value) { Value = value; } public virtual int Twice() => Value * 2; public int Get() => Value + 1; }
        public class LoudThing : Thing { public LoudThing(int value) : base(value) { } public override int Twice() => Value * 7; }
        public sealed class ShutThing : IThing { public int Value; public ShutThing(int value) { Value = value; } public int Twice() => Value * 5; public int Get() => Value + 2; }
        public class ThingHolder { public Thing Held; public ThingHolder(Thing held) { Held = held; } }
        public class ShutHolder { public ShutThing Held; public ShutHolder(ShutThing held) { Held = held; } }

        public class NarrowSet { public byte Small; public sbyte Signed; public bool Flag; }

        public struct Pair { public int A; public int B; }

        public class Leaking { public int Value; public Leaking(int value) { Value = value; Registry.Seen = this; } }
        public static class Registry { public static Leaking Seen; public static object Any; }
        public class Counting { public int Value; public Counting(int value) { Value = value + ++Kept.Calls; } }

        [StructLayout(LayoutKind.Explicit)]
        public class Overlapping { [FieldOffset(0)] public int Whole; [FieldOffset(0)] public byte Low; public Overlapping() { } }

        public class Animal { public int Legs; public int Age; public Animal(int legs) { Legs = legs; } }
        public class Dog : Animal { public new int Age; public Dog(int age) : base(4) { Age = age; } }
        public class Holder<T> { public T Value; public int Count; public Holder(T value) { Value = value; Count = 1; } }
        public class Watched { public volatile int Value; public Watched(int value) { Value = value; } }

        public class Many
        {
            public int F0, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12, F13, F14, F15, F16, F17, F18, F19, F20, F21, F22, F23, F24, F25, F26, F27, F28, F29, F30, F31, F32, F33, F34, F35, F36, F37, F38, F39, F40, F41, F42, F43, F44, F45, F46, F47, F48, F49, F50, F51, F52, F53, F54, F55, F56, F57, F58, F59, F60, F61, F62, F63, F64, F65, F66, F67, F68, F69;
        }

        // An iterator as the library writes one: its first enumeration is the object itself, and any other a copy.
        public abstract class Sequence<T> : IEnumerable<T>, IEnumerator<T>
        {
            private readonly int _thread;
            protected int _state;
            protected T _current;
            protected Sequence() { _thread = Environment.CurrentManagedThreadId; }
            public T Current => _current;
            object IEnumerator.Current => _current;
            public abstract Sequence<T> Clone();
            public abstract bool MoveNext();
            public virtual void Dispose() { _current = default; _state = -1; }
            public IEnumerator<T> GetEnumerator()
            {
                Sequence<T> enumerator = _state == 0 && _thread == Environment.CurrentManagedThreadId ? this : Clone();
                enumerator._state = 1;
                return enumerator;
            }
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            public void Reset() { }
        }

        public sealed class Upto : Sequence<int>
        {
            private readonly int _count;
            public Upto(int count) { _count = count; }
            public override Sequence<int> Clone() { Kept.Calls++; return new Upto(_count); }
            public override bool MoveNext()
            {
                if (_state <= 0 || _state > _count) return false;
                _current = _state++;
                return true;
            }
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Touch(Point point) { point.X += 10; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Set(ref int value) { value = 77; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Opaque(int value) => value;
            [MethodImpl(MethodImplOptions.NoInlining)] private static void TouchLast() { if (Kept.Last != null) Kept.Last.X += 100; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int ThrowIf(int value) => value == 0 ? throw new InvalidOperationException() : value;

            [MethodImpl(MethodImplOptions.NoInlining)] public static int Constructed(int value) { var p = new Point(value, 9); return p.X * 100 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Defaults()
            {
                var k = new Kinds();
                return k.Small + k.Middle + (int)k.Single + (int)k.Double + (int)k.Long + (k.Flag ? 1 : 0) + k.Letter + (int)k.Shade + k.Pair.A +
                    (k.Text == null ? 1000 : 0);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Narrow(int value)
            {
                var k = new Kinds(value); var s = new Kinds(); s.Small = unchecked((byte)(value + 1)); s.Signed = unchecked((sbyte)value);
                return k.Small + k.Middle * 1000 + k.Signed + s.Small * 7 + s.Signed;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int NarrowConstant()
            {
                var s = new NarrowSet(); s.Small = 255; s.Signed = -1; s.Flag = true; return s.Small * 2 + s.Signed + (s.Flag ? 5 : 0);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Floats(double value)
            {
                var k = new Kinds(value); return (k.Single == value ? 1 : 0) + (k.Double == value ? 2 : 0) + (int)(k.Single * 1000);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Structs(int value)
            {
                var pair = new Pair { A = value, B = 2 }; var k = new Kinds(pair); pair.A = 50; return k.Pair.A * 10 + k.Pair.B + pair.A;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredLater(int value) { var p = new Point(value, 1); p.X = value * 3; p.Y = 8; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredThroughCopy(int value) { var p = new Point(value, 1); var q = p; q.X = 40; q.Y++; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredBeforeCopy(int value) { var p = new Point(value, 1); p.X = 2; var q = p; p = new Point(5, 6); q.Y = 3; return p.X * 1000 + p.Y * 100 + q.X * 10 + q.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int SlotChangedAfter(int value) { var a = value + 1; var p = new Point(a, a); a = Opaque(90); return p.X + p.Y + a; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ArgumentChangedAfter(int value) { var p = new Point(value, value); value = Opaque(90); return p.X + p.Y + value; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ArgumentAddressTaken(int value) { var p = new Point(value, value); Set(ref value); return p.X + p.Y + value; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LocalAddressTaken(int value)
            {
                var a = value; ref var r = ref a; var p = new Point(a, 1); r = 55; return p.X * 100 + a;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int FieldAddressTaken(int value) { var p = new Point(value, 1); ref var x = ref p.X; x = 31; Set(ref p.Y); return p.X * 100 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Joined(bool first) { var p = first ? new Point(1, 2) : new Point(3, 4); p.Y += 1; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int JoinedFields(bool first) { var p = new Point(1, 2); if (first) p.X = 5; else p.Y = 6; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int AliasOrNew(bool alias)
            {
                var p = new Point(1, 2); var q = new Point(3, 4); var r = alias ? p : q; r.X = 9; r.Y = 8; return p.X * 1000 + p.Y * 100 + q.X * 10 + q.Y;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Loop(int count) { var sum = 0; for (var i = 0; i < count; i++) { var p = new Point(i, 3); p.Y += i; sum += p.X * p.Y; } return sum; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LoopOlder(int count)
            {
                var sum = 0; Point older = null;
                for (var i = 0; i < count; i++) { var p = new Point(i, 3); if (older != null) { older.X = 100; sum += p.X + older.Y; } sum += p.X; p.Y = i; older = p; }
                return sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LoopFieldGrows(int count) { var p = new Point(0, 1); while (p.X < count) { p.X++; p.Y *= 2; } return p.X * 100 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LoopSlotGrows(int count) { var a = 1; var p = new Point(a, 1); var sum = 0; for (var i = 0; i < count; i++) { sum += p.X; a += i; sum += a; p.Y = a; } return sum + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LoopSwaps(int count)
            {
                var p = new Point(1, 0); var q = new Point(2, 0);
                for (var i = 0; i < count; i++) { p.Y += p.X; var t = p; p = q; q = t; }
                return p.X * 1000 + p.Y * 100 + q.X * 10 + q.Y;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Escapes(int value) { var p = new Point(value, 1); var before = p.X; Touch(p); return before * 100 + p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EscapesToField(int value) { var p = new Point(value, 1); Kept.Last = p; p.X = 5; TouchLast(); var x = p.X; Kept.Last = null; return x; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EscapesToArray(int value) { var p = new Point(value, 1); var a = new Point[2]; a[Opaque(1)] = p; a[Opaque(1)].X = 66; return p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EscapesInObject(int value)
            {
                var p = new Point(value, 1); var k = new Kept(2, p); Registry.Any = k; TouchAny(); return p.X * 10 + k.Number;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void TouchAny() { var k = (Kept)Registry.Any; k.Number++; k.Inner.X = 44; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EscapesByConstructor(int value) { var l = new Leaking(value); TouchSeen(); return l.Value; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void TouchSeen() { Registry.Seen.Value += 20; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Nested(int value) { var k = new Kept(1, new Point(value, 2)); return k.Inner.X * 10 + k.Inner.Y + k.Number; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int NestedChanged(int value) { var p = new Point(value, 2); var k = new Kept(1, p); k.Inner.X = 8; p.Y = 7; return k.Inner.X * 100 + k.Inner.Y * 10 + p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int NestedReplaced(int value) { var p = new Point(value, 2); var k = new Kept(1, p); p = new Point(9, 9); k.Inner.Y = 6; return k.Inner.X * 100 + k.Inner.Y * 10 + p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int SelfReference(int value) { var p = new Point(value, 2); p.Next = p; p.Next.Next.X = 12; Touch(p.Next); return p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int HandlerReads(int value)
            {
                var p = new Point(1, 2);
                try { p.X = 5; ThrowIf(value); p.X = 6; ThrowIf(value - 1); p.Y = 9; } catch (InvalidOperationException) { return p.X * 10 + p.Y; }
                return -1;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int FinallyWrites(int value) { var p = new Point(value, 2); try { p.Y = 3; Opaque(1); } finally { p.X = 70; } return p.X + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int FinallyWritesSlot(int value) { var a = value; var p = new Point(a, 2); try { Opaque(1); } finally { a = Opaque(80); } return p.X * 100 + a; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int FinallyInLoop(int count)
            {
                var p = new Point(0, 0); for (var i = 0; i < count; i++) { try { if (i == 2) continue; p.X += 1; } finally { p.Y += 10; } } return p.X * 100 + p.Y;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ThrownBetween(int value)
            {
                var p = new Point(1, 2); try { p = new Point(3, 4); ThrowIf(value); p = new Point(5, 6); } catch (InvalidOperationException) { p.Y = 30; } return p.X * 100 + p.Y;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int FilterWrites(int value)
            {
                var p = new Point(1, 2); try { p.X = 4; ThrowIf(value); } catch (Exception) when ((p.X = Opaque(8)) == 8) { p.Y = p.X; } return p.X * 100 + p.Y;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int SideEffect(int value) { Kept.Calls = 0; var c = new Counting(value); var d = new Counting(value); return c.Value * 10 + d.Value; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Explicit(int value) { var o = new Overlapping(); o.Whole = value; o.Low = 9; var low = o.Low; return o.Whole + low; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Inherited(int value) { var d = new Dog(value); d.Legs++; return d.Legs * 10 + d.Age; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Hidden(int value) { var d = new Dog(value); ((Animal)d).Age = 50; return d.Age * 100 + ((Animal)d).Age; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int GenericInt(int value) { var h = new Holder<int>(value); h.Count += h.Value; return h.Count * 10 + h.Value; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int GenericString(int value) => Generic(value.ToString());
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Generic<T>(T value) { var h = new Holder<T>(value); h.Count += h.Value.ToString().Length; return h.Count; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Null() { var k = new Kept(1); if (k.Inner == null) return 1; return k.Inner.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Chosen(int value) { var k = new Kept(value); if (k.Number == 1) k.Number = 11; else k.Number = 22; return k.Number; }
            // The object waits on the stack while a comparison branches to the value to store.
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredChoice(int value) { var p = new Point(1, 2); p.X = value == 1 ? 7 : value * 3; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredUnequalChoice(int value) { var p = new Point(1, 2); p.X = value != 1 ? 7 : value * 3; return p.X * 10 + p.Y; }
            // The comparison takes one object, and the store's waits below it.
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredByIdentity(bool same) { var p = new Point(1, 2); var q = new Point(3, 4); var r = same ? q : null; p.X = q == r ? 7 : q.Y; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredByDifference(bool same) { var p = new Point(1, 2); var q = new Point(3, 4); var r = same ? q : null; p.X = q != r ? 7 : q.Y; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredChoiceOfTwo(int value) { var p = new Point(1, 2); p.Y = value != 4 && value * 2 != 9 ? value + 3 : value * 5; return p.X * 100 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredReferenceChoice(int value) { var p = new Point(1, 2); p.Next = value == 1 ? new Point(3, 4) : new Point(5, 6); return p.Next == null ? -1 : p.Next.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int StoredSmaller(int value) { var p = new Point(1, 2); p.X = value < 4 ? value + 20 : 4; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Finish(int sum) { var calls = Kept.Calls; Kept.Calls = 0; return sum * 10 + calls; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateOnce(int count) { Kept.Calls = 0; var sum = 0; foreach (var item in new Upto(count)) sum += item; return Finish(sum); }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateTwice(int count)
            {
                Kept.Calls = 0; var source = new Upto(count); var sum = 0; foreach (var item in source) sum += item; foreach (var item in source) sum += item * 100; return Finish(sum);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateNested(int count)
            {
                Kept.Calls = 0; var source = new Upto(count); var sum = 0; foreach (var a in source) foreach (var b in source) sum += a * b; return Finish(sum);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateSecondAfterFirst(int count)
            {
                Kept.Calls = 0; var source = new Upto(count); var first = source.GetEnumerator(); var second = source.GetEnumerator();
                first.MoveNext(); first.MoveNext(); second.MoveNext(); return Finish(first.Current * 10 + second.Current + (ReferenceEquals(first, second) ? 500 : 0));
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateBroken(int count)
            {
                Kept.Calls = 0; var source = new Upto(count); var sum = 0; foreach (var item in source) { sum += item; if (item == 2) break; } foreach (var item in source) sum += item; return Finish(sum);
            }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Sum(IEnumerable<int> source) { var sum = 0; foreach (var item in source) sum += item; return sum; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateShared(int count) { Kept.Calls = 0; var source = new Upto(count); var sum = Sum(source); foreach (var item in source) sum += item * 10; return Finish(sum); }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateLinq(int count) { var list = new List<int> { 1, 2, 3, count }; var sum = 0; foreach (var item in list.Where(static item => item != 2)) sum += item; return sum; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateLinqTwice(int count)
            {
                var list = new List<int> { 1, 2, 3, count }; var query = list.Where(static item => item != 2).Select(static item => item * 2); var sum = 0;
                foreach (var item in query) sum += item; list.Add(7); foreach (var item in query) sum += item * 100; return sum;
            }
            private static IEnumerable<int> Yielded(int count) { for (var i = 0; i < count; i++) yield return i * i; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateYield(int count) { var sum = 0; foreach (var item in Yielded(count)) sum += item; return sum; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumerateYieldTwice(int count) { var source = Yielded(count); var sum = 0; foreach (var item in source) sum += item; foreach (var item in source) sum += item * 100; return sum; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int VolatileField(int value) { var w = new Watched(value); w.Value += 2; return w.Value; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Exchanged(int value) { var p = new Point(value, 1); System.Threading.Interlocked.Exchange(ref p.X, 15); return p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int InLambda(int value) { var n = value; Action add = () => n += 5; add(); add(); return n; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Swapped(int value) { var p = new Point(value, 8); var t = p.X; p.X = p.Y; p.Y = t; return p.X * 10 + p.Y; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CoalescedReceiver(int value) { var p = new Point(value, 2); var q = p.Next ?? p; q.X = 21; return p.X; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ReadBeforeWrite(int value) { var p = new Point(value, 2); return p.X + (p.X = 40) * 10 + p.X * 100; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int WriteInArgument(int value) { var a = value; var p = new Point(a, a = 9); return p.X * 100 + p.Y * 10 + a; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int BoolField(bool flag) { var k = new Kinds(flag); return k.Flag ? 1 : 2; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int CharField(char letter) { var k = new Kinds(letter); return k.Letter + 1; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int LongField(long value) { var k = new Kinds(value); k.Long += 3; return (int)(k.Long >> 32) * 10 + (int)k.Long; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int EnumField(Color shade) { var k = new Kinds(shade); var was = k.Shade; k.Shade = Color.Blue; return (int)was * 10 + (int)k.Shade; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ManyFields(int value) { var m = new Many(); m.F0 = 0 + value; m.F1 = 1 + value; m.F2 = 2 + value; m.F3 = 3 + value; m.F4 = 4 + value; m.F5 = 5 + value; m.F6 = 6 + value; m.F7 = 7 + value; m.F8 = 8 + value; m.F9 = 9 + value; m.F10 = 10 + value; m.F11 = 11 + value; m.F12 = 12 + value; m.F13 = 13 + value; m.F14 = 14 + value; m.F15 = 15 + value; m.F16 = 16 + value; m.F17 = 17 + value; m.F18 = 18 + value; m.F19 = 19 + value; m.F20 = 20 + value; m.F21 = 21 + value; m.F22 = 22 + value; m.F23 = 23 + value; m.F24 = 24 + value; m.F25 = 25 + value; m.F26 = 26 + value; m.F27 = 27 + value; m.F28 = 28 + value; m.F29 = 29 + value; m.F30 = 30 + value; m.F31 = 31 + value; m.F32 = 32 + value; m.F33 = 33 + value; m.F34 = 34 + value; m.F35 = 35 + value; m.F36 = 36 + value; m.F37 = 37 + value; m.F38 = 38 + value; m.F39 = 39 + value; m.F40 = 40 + value; m.F41 = 41 + value; m.F42 = 42 + value; m.F43 = 43 + value; m.F44 = 44 + value; m.F45 = 45 + value; m.F46 = 46 + value; m.F47 = 47 + value; m.F48 = 48 + value; m.F49 = 49 + value; m.F50 = 50 + value; m.F51 = 51 + value; m.F52 = 52 + value; m.F53 = 53 + value; m.F54 = 54 + value; m.F55 = 55 + value; m.F56 = 56 + value; m.F57 = 57 + value; m.F58 = 58 + value; m.F59 = 59 + value; m.F60 = 60 + value; m.F61 = 61 + value; m.F62 = 62 + value; m.F63 = 63 + value; m.F64 = 64 + value; m.F65 = 65 + value; m.F66 = 66 + value; m.F67 = 67 + value; m.F68 = 68 + value; m.F69 = 69 + value; return m.F0 * 1 + m.F1 * 2 + m.F2 * 3 + m.F3 * 4 + m.F4 * 5 + m.F5 * 6 + m.F6 * 7 + m.F7 * 1 + m.F8 * 2 + m.F9 * 3 + m.F10 * 4 + m.F11 * 5 + m.F12 * 6 + m.F13 * 7 + m.F14 * 1 + m.F15 * 2 + m.F16 * 3 + m.F17 * 4 + m.F18 * 5 + m.F19 * 6 + m.F20 * 7 + m.F21 * 1 + m.F22 * 2 + m.F23 * 3 + m.F24 * 4 + m.F25 * 5 + m.F26 * 6 + m.F27 * 7 + m.F28 * 1 + m.F29 * 2 + m.F30 * 3 + m.F31 * 4 + m.F32 * 5 + m.F33 * 6 + m.F34 * 7 + m.F35 * 1 + m.F36 * 2 + m.F37 * 3 + m.F38 * 4 + m.F39 * 5 + m.F40 * 6 + m.F41 * 7 + m.F42 * 1 + m.F43 * 2 + m.F44 * 3 + m.F45 * 4 + m.F46 * 5 + m.F47 * 6 + m.F48 * 7 + m.F49 * 1 + m.F50 * 2 + m.F51 * 3 + m.F52 * 4 + m.F53 * 5 + m.F54 * 6 + m.F55 * 7 + m.F56 * 1 + m.F57 * 2 + m.F58 * 3 + m.F59 * 4 + m.F60 * 5 + m.F61 * 6 + m.F62 * 7 + m.F63 * 1 + m.F64 * 2 + m.F65 * 3 + m.F66 * 4 + m.F67 * 5 + m.F68 * 6 + m.F69 * 7; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int Recursion(int depth) { var p = new Point(depth, 1); if (depth > 0) p.Y = Recursion(depth - 1) + p.X; return p.X + p.Y; }

            [MethodImpl(MethodImplOptions.NoInlining)] public static int ObjectSlotFirstNew(int value)
            {
                object o; IThing i; Thing t; t = new Thing(value); o = t; i = t; var holder = new ThingHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ObjectSlotFirstOverride(int value)
            {
                object o; IThing i; Thing t; t = new LoudThing(value); o = t; i = t; var holder = new ThingHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ObjectSlotFirstSealed(int value)
            {
                object o; IThing i; ShutThing t; t = new ShutThing(value); o = t; i = t; var holder = new ShutHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int InterfaceSlotFirstNew(int value)
            {
                IThing i; object o; Thing t; t = new Thing(value); o = t; i = t; var holder = new ThingHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int InterfaceSlotFirstOverride(int value)
            {
                IThing i; object o; Thing t; t = new LoudThing(value); o = t; i = t; var holder = new ThingHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int InterfaceSlotFirstSealed(int value)
            {
                IThing i; object o; ShutThing t; t = new ShutThing(value); o = t; i = t; var holder = new ShutHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10;
                return ReferenceEquals(o, i) && o is IThing same ? sum + i.Get() * 100 + same.Get() * 1000 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ObjectSlotFirst(Thing given)
            {
                object o; Thing t; t = given; o = t; var holder = new ThingHolder(t); var sum = holder.Held.Value + holder.Held.Twice() * 10; return o == (object)t ? sum : -sum;
            }
            // The cast that does nothing stores a slot declared object to a field of the class.
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ReinterpretedLocal(int value)
            {
                object o = new LoudThing(value); var holder = new ThingHolder(Unsafe.As<Thing>(o)); var sum = holder.Held.Value + holder.Held.Twice() * 10; return o is IThing i ? sum + i.Get() * 100 : -sum;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int ReinterpretedArgument(object given)
            {
                var holder = new ThingHolder(Unsafe.As<Thing>(given)); var sum = holder.Held.Value + holder.Held.Twice() * 10; return given is IThing i ? sum + i.Get() * 100 : -sum;
            }

            public static int[] Results() =>
            [
        {{string.Join(",\n", Cases)}}
            ];

            public static int Print(int input)
            {
                foreach (var result in Results()) Console.WriteLine(result);
                return 0;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void FieldsReadAsOnDesktop(WasmTarget target, FinalWasmOptimization optimization)
    {
        var expected = InProcessDesktopResults.Of(Source, "FreshFields.Desktop");
        Assert.Equal(Cases.Length, expected.Length);

        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"FreshFields{target}{optimization}", Source);
        var compilation = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Print", target) with
        { Optimization = optimization });
        var actual = CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(
                compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse)
            .ToArray();
        Assert.Equal(Cases.Length, actual.Length);

        var differences = Enumerable.Range(0, Cases.Length)
            .Where(index => actual[index] != expected[index])
            .Select(index => $"{Cases[index]}: {actual[index]}, desktop {expected[index]}")
            .ToList();
        Assert.True(differences.Count == 0,
            $"{differences.Count} of {Cases.Length} cases differ from desktop:\n" + string.Join("\n", differences));
    }

    // The first enumeration of a sequence made here is of the sequence itself, so the copy its GetEnumerator would make
    // goes. A second one makes a copy, as the state is no longer the constructor's. None and O0 keep the calls.
    [Theory]
    [InlineData(FinalWasmOptimization.None, true)]
    [InlineData(FinalWasmOptimization.O0, true)]
    [InlineData(FinalWasmOptimization.O1, false)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void AFirstEnumerationMakesNoCopy(FinalWasmOptimization optimization, bool copies)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Fixture", Source);
        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(
            assets, assembly, "EntryPoint", "Print", WasmTarget.Wasm32) with
        { Optimization = optimization });

        Assert.Equal(copies, MayCopy(result, "EnumerateOnce"));
        Assert.True(MayCopy(result, "EnumerateTwice"));
        Assert.True(MayCopy(result, "EnumerateSecondAfterFirst"));
        Assert.True(MayCopy(result, "EnumerateShared"));
    }

    // Whether the entry point's method calls the copy, or the method that may make one, or makes one itself where both are inlined:
    // a second object beside the sequence.
    private static bool MayCopy(CompilationResult result, string method)
    {
        var body = result.Program.Methods.Values.Single(body => body.Method.DeclaringType.FullName == "EntryPoint" && body.Method.Definition.Name == method).Body;
        return body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance { Value.Definition.Name: "Clone" or "GetEnumerator" }) ||
            body.Instructions.Count(static instruction => instruction is
            {
                Operation: CilOperation.NewObject,
                Operand: CilOperand.MethodInstance { Value.DeclaringType.FullName: "Upto" },
            }) > 1;
    }
}
