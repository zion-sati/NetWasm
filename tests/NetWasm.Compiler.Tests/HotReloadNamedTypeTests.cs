// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The program has these types, and none of its code names one in a typeof. A hot-reload build has their Type objects all the same.
public sealed class HotReloadNamedTypeTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadNamedType");

    public static TheoryData<string, string> Edits { get; } = new()
    {
        { "typeof(Held).Name.Length", "last, last" },
        { "typeof(Held[]).Name.Length", "last, last" },
        { "typeof(Box<Held>).Name.Length + typeof(Box<Held>).GetGenericArguments().Length", "last, last" },
        { "typeof(Spot).Name.Length + (typeof(Spot).IsValueType ? 10 : 20)", "last, last" },
        // It is the object that the program's own GetType gives.
        { "(s_held[0].GetType() == typeof(Held) ? 1 : 2) + (ReferenceEquals(s_type, typeof(Held)) ? 10 : 20)", "last, last" },
        { "(typeof(IGo).IsAssignableFrom(typeof(Held)) ? 1 : 2) + (typeof(Held).BaseType.BaseType is null ? 10 : 20)", "last, last" },
        { "Is<Held>(s_held[0]) + Is<Spot>(new Spot()) * 10 + Is<Held[]>(s_held) * 100", "last, last" },
        { "Same(s_held[0], s_held[0]) + Same(new Spot { X = 1 }, new Spot { X = 1 }) * 10 + Same(s_held, null) * 100", "last, last" },
        { "System.Attribute.IsDefined(typeof(Held), typeof(ObsoleteAttribute), false) ? 1 : 2", "last, last" },
        { "new Dictionary<Held, int> { [s_held[0]] = 4 }[s_held[0]]", "last, last" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnEditMayBeTheFirstToNameAType(string edited, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 }) _edits.Follow(target, edited, served, Source("value"), Source(edited), Source($"value + ({edited})"));
    }

    private static string Source(string edited) => $$"""
        #pragma warning disable CS0612
        using System;
        using System.Collections.Generic;
        public interface IGo { int Go(); }
        [Obsolete] public class Held : IGo { public int Side = 1; public int Go() => Side; }
        public struct Spot { public int X; }
        public class Other { }
        public struct Pair { public int X; }
        public class Box<T> { public T Value; }
        public static class EntryPoint
        {
            private static readonly Held[] s_held = { new Held() };
            private static readonly Box<Held> s_box = new Box<Held> { Value = s_held[0] };
            private static Type s_type;
            private static int Is<T>(object value) => value.GetType() == typeof(T) ? 1 : 2;
            private static int Same<T>(T one, T other) => EqualityComparer<T>.Default.Equals(one, other) ? 1 : 2;
            private static int Edit(int value) => {{edited}};
            public static int Run(int value)
            {
                s_type = ((object)s_box.Value).GetType();
                object spot = new Spot { X = value };
                return Edit(value) + s_type.Name.Length + ((IGo)s_held[0]).Go() + spot.GetType().Name.Length + Is<string>("") + Same("", "") + Same(1, value) + Same(new Other(), new Other()) + Same(new Pair(), new Pair()) +
                    new Dictionary<string, int> { ["a"] = 1 }["a"] + new Dictionary<Other, int> { [new Other()] = 1 }.Count + (typeof(string).GetGenericArguments().Length + (typeof(IGo).IsAssignableFrom(typeof(string)) ? 1 : 0) + (typeof(string).BaseType is null ? 1 : 0));
            }
        }
        """;
}
