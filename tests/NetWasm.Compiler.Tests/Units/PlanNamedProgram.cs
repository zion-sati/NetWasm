// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Units;

/// <summary>
/// A program whose own methods the module's plans name: JavaScript and native imports, callbacks, members that are run by
/// reflection, and the delegates of an expression tree. The class before them moves the tokens those names hold.
/// </summary>
internal static class PlanNamedProgram
{
    public static string Source(string types = "", string body = "") => $$"""
        using System;
        using System.Linq.Expressions;
        using System.Reflection;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;
        public abstract class Shape { public abstract int Area(); }
        {{types}}
        public class Box
        {
            public int Value;
            public virtual int Twice() => Value * 2;
        }

        public static unsafe class EntryPoint
        {
            public static int Run(int input)
            {
                Expression<Func<Box, int>> read = box => box.Value + box.Twice();
                var box = new Box { Value = input };
                var total = read.Compile()(box) + (int)typeof(Box).GetMethod("Twice")!.Invoke(box, null)!;
                Delegate add = (Func<int, int>)(value => value + total);
                total += (int)add.DynamicInvoke(3)!;
                using var subscription = Host.Register(value => value * 2);
                total += Host.FetchAsync().Id + Host.Add(input, 2);
                delegate* unmanaged[Cdecl]<int, int> thrice = &Thrice;
                total += thrice == null ? 1 : 0;
                {{body}}
                return total;
            }

            [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
            private static int Thrice(int value) => value * 3;
        }

        internal static class Host
        {
            [JSImport("register", "repro.host")]
            internal static extern JSSubscription Register(Func<int, int> callback);

            [JSImport("fetch", "repro.host")]
            internal static extern Task<int> FetchAsync();

            [DllImport("native_math", EntryPoint = "add")]
            internal static extern int Add(int a, int b);
        }
        """;
}
