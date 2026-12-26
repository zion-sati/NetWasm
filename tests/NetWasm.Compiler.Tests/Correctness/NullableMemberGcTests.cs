// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class NullableMemberGcTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void NullableMemberResultsAndExpressionReceiversSurviveCollections() =>
        runner.Run(new("NullableMemberRoots", "NullableMemberRoots", Source, [42])
        {
            ExpectedReturnValue = 42,
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection |
                OracleRuntimeCapabilities.Finalization,
            Matrix = new(CorpusMatrixProfile.Extended, Backend: CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        using System;
        using System.Linq.Expressions;
        using System.Runtime.CompilerServices;
        namespace NullableMemberRoots;

        public sealed class Witness
        {
            public static int Finalized;
            ~Witness() => Finalized++;
        }

        public enum Code : long { High = 1L << 40 }
        public class Model
        {
            public int? Field;
            public long? Stored;
            public Code? Enum;
            public virtual long? Number => 0;
            public Code? EnumValue
            {
                get { Collect(); return Enum; }
            }
            public static void Collect()
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        public struct Named { public string Text; public object Tag; }
        public class Holder
        {
            public Named? Name;
            public Holder() { }
            public Holder(Named? first, Named? second) { Model.Collect(); Name = first; Second = second; }
            public Named? Second;
            public static string Join(Named? first, int? number, Named? second)
            {
                Model.Collect();
                return first!.Value.Text + number + second!.Value.Text + first.Value.Tag + second.Value.Tag;
            }
        }

        public sealed class Derived : Model
        {
            public override long? Number
            {
                get { Collect(); return Stored; }
            }
        }

        public static class EntryPoint
        {
            private static int stage;
            public static int Trace() => stage;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CreateGarbage() => _ = new Witness();

            public static int Run(int input)
            {
                stage = 1;
                CreateGarbage();
                Model.Collect();
                if (Witness.Finalized != 1) return 1;
                stage = 2;
                var model = new Derived();
                Expression<Func<Model, int?>> fieldExpression = value => value.Field;
                Expression<Func<Model, long?>> getterExpression = value => value.Number;
                Expression<Func<Model, Code?>> enumExpression = value => value.EnumValue;
                stage = 3;
                var field = fieldExpression.Compile();
                var getter = getterExpression.Compile();
                var enumGetter = enumExpression.Compile();
                stage = 4;
                if (field(model) != null || getter(model) != null || enumGetter(model) != null) return 2;
                model.Field = input;
                model.Stored = 1L << 40;
                model.Enum = Code.High;
                stage = 5;
                // Keep all three boxed nullable results live across real collection.
                object? first = field(model);
                object? second = getter(model);
                object? third = enumGetter(model);
                stage = 6;
                Model.Collect();
                if (first is null || second is null || third is null) return 5;
                if ((int)first != input || (long)second != 1L << 40 || (Code)third != Code.High) return 3;
                model.Field = null;
                model.Stored = null;
                model.Enum = null;
                stage = 7;
                Model.Collect();
                if (field(model) != null || getter(model) != null || enumGetter(model) != null) return 4;
                stage = 8;
                return NullablesWithReferences() ? input : 6;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static Named Fresh(int number) => new() { Text = "t" + number, Tag = "g" + number };

            // The only references to the strings are in the nullables the calls take and the fields hold.
            private static bool NullablesWithReferences()
            {
                Expression<Func<int, string>> join = n => Holder.Join(Fresh(n), n, Fresh(n + 1));
                Expression<Func<int, Holder>> make = n => new Holder(Fresh(n), Fresh(n + 1));
                Expression<Func<int, Holder>> fill = n => new Holder { Name = Fresh(n), Second = Fresh(n + 1) };
                if (join.Compile()(3) != "t33t4g3g4") return false;
                foreach (var build in new[] { make, fill })
                {
                    var holder = build.Compile()(5);
                    Model.Collect();
                    for (var index = 0; index < 100; index++) _ = "x" + index;
                    if (holder.Name!.Value.Text + holder.Name.Value.Tag + holder.Second!.Value.Text + holder.Second.Value.Tag != "t5g5t6g6")
                        return false;
                }
                return true;
            }
        }
        """;
}
