// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An interpolated hole that formats a primitive integer as hexadecimal with a constant format writes what desktop .NET
// writes, through a string's handler or a StringBuilder's, with or without alignment, and carries no parser of item
// formats where the handler has no custom formatter. A handler that may have one keeps the handler's own formatting.
public sealed class InterpolatedHexHoleCompilationTests
{
    private const string Types = """
        public sealed class IntegerFormatter : IFormatProvider, ICustomFormatter
        {
            public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;
            public string Format(string? format, object? arg, IFormatProvider? formatProvider) => arg is int i ? "#" + i + format : null!;
        }

        public static class Handlers
        {
            // A provider site and a plain one in one method, so a handler local may serve both.
            public static string Mixed(int value)
            {
                var builder = new System.Text.StringBuilder();
                builder.Append(new IntegerFormatter(), $"{value:X2}");
                builder.Append($"|{value:X2}");
                builder.Append(new IntegerFormatter(), $"|{value,5:x}");
                return builder.ToString();
            }

            // A handler passed by reference to a method that builds it again with a custom formatter.
            public static string Rebuilt(int value)
            {
                var handler = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(0, 1);
                Rebuild(ref handler);
                handler.AppendFormatted(value, "X4");
                return handler.ToStringAndClear();
            }

            private static void Rebuild(ref System.Runtime.CompilerServices.DefaultInterpolatedStringHandler handler)
            {
                handler.ToStringAndClear();
                handler = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(0, 1, new IntegerFormatter());
            }

            // A handler built by hand that takes the invariant culture directly, not from a local.
            public static string DirectByHand(int value)
            {
                var handler = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(1, 1,
                    System.Globalization.CultureInfo.InvariantCulture);
                handler.AppendFormatted(value, "X4");
                handler.AppendLiteral("|");
                return handler.ToStringAndClear();
            }

            // A provider local that starts as the invariant culture and may become a custom formatter.
            public static string Conditional(int value)
            {
                IFormatProvider provider = System.Globalization.CultureInfo.InvariantCulture;
                if (value > 40)
                {
                    provider = new IntegerFormatter();
                }
                return string.Create(provider, $"{value:X4}|{(byte)value:x2}");
            }

            // A handler built by hand with a provider chosen on two paths: no one instruction pushed it.
            public static string ByHand(int value)
            {
                var handler = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(0, 1,
                    value > 40 ? new IntegerFormatter() : System.Globalization.CultureInfo.InvariantCulture);
                handler.AppendFormatted(value, "X4");
                return handler.ToStringAndClear();
            }

            // A handler appended to through a reference chosen on two paths: no one instruction pushed its address.
            public static string EitherHandler(int value)
            {
                var first = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(0, 1);
                var second = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(0, 1);
                (value > 3 ? ref first : ref second).AppendFormatted(value, "x2");
                return first.ToStringAndClear() + "|" + second.ToStringAndClear();
            }

            // A provider chosen on two paths straight into the call: no one instruction pushed it.
            public static string Chosen(int value) =>
                string.Create(value > 40 ? new IntegerFormatter() : System.Globalization.CultureInfo.InvariantCulture, $"{value:X4}");

            public static string Decoded(byte[] bytes)
            {
                try
                {
                    return new System.Text.UTF8Encoding(false, true).GetString(bytes);
                }
                catch (System.Text.DecoderFallbackException exception)
                {
                    return exception.Message;
                }
            }
        }
        """;

    public static TheoryData<bool, WasmTarget> Targets => new()
    {
        { false, WasmTarget.Wasm32 },
        { true, WasmTarget.Wasm32 },
        { true, WasmTarget.Wasm64 },
    };

    [Theory]
    [MemberData(nameof(Targets))]
    public void FormatsAsDesktopDoes(bool optimize, WasmTarget target)
    {
        var input = 42;
        var checks = new StringBuilder();
        var count = 0;
        Check("$\"[{(byte)input:X2}]\"", $"[{(byte)input:X2}]");
        Check("$\"{input:x}|{input:X8}|{(sbyte)-input:X}|{(short)-input:x4}|{-(long)input:X}\"",
            $"{input:x}|{input:X8}|{(sbyte)-input:X}|{(short)-input:x4}|{-(long)input:X}");
        Check("$\"{(ushort)input:X1}|{(uint)input:X0}|{(ulong)0:x}|{ulong.MaxValue - (ulong)input:X}|{int.MinValue:x}\"",
            $"{(ushort)input:X1}|{(uint)input:X0}|{(ulong)0:x}|{ulong.MaxValue - (ulong)input:X}|{int.MinValue:x}");
        Check("$\"[{input,6:X}][{input,-6:x2}][{(byte)input,1:X4}][{-input,-12:X}]\"",
            $"[{input,6:X}][{input,-6:x2}][{(byte)input,1:X4}][{-input,-12:X}]");
        Check("$\"{input:X99}|{new string('y', 300)}{(long)input,280:x}\"",
            $"{input:X99}|{new string('y', 300)}{(long)input,280:x}");
        Check("string.Create(System.Globalization.CultureInfo.InvariantCulture, $\"{input:X4}|{input,3:x}\")",
            string.Create(CultureInfo.InvariantCulture, $"{input:X4}|{input,3:x}"));
        Check("string.Create(null, $\"{input:X4}\")", string.Create(null, $"{input:X4}"));
        Check("string.Create(new IntegerFormatter(), $\"{input:X4}|{(byte)input:X2}|{input,6:x}\")",
            string.Create(new IntegerFormatter(), $"{input:X4}|{(byte)input:X2}|{input,6:x}"));
        Check("new System.Text.StringBuilder().Append($\"[{(byte)input:X2}]\").Append($\"{input,5:x}|{input,-4:X}|\").ToString()",
            new StringBuilder().Append(CultureInfo.InvariantCulture, $"[{(byte)input:X2}]").Append(CultureInfo.InvariantCulture, $"{input,5:x}|{input,-4:X}|").ToString());
        Check("new System.Text.StringBuilder(\"a\").Append(System.Globalization.CultureInfo.InvariantCulture, $\"{input:X3}\").ToString()",
            new StringBuilder("a").Append(CultureInfo.InvariantCulture, $"{input:X3}").ToString());
        Check("new System.Text.StringBuilder().Append(new IntegerFormatter(), $\"{input:X3}|{(byte)input:X2}\").ToString()",
            new StringBuilder().Append(new IntegerFormatter(), $"{input:X3}|{(byte)input:X2}").ToString());
        Check("Handlers.Mixed(input)", Mixed(input));
        Check("Handlers.Rebuilt(input)", Rebuilt(input));
        Check("Handlers.DirectByHand(input)", DirectByHand(input));
        Check("Handlers.Conditional(input)", Conditional(input));
        Check("Handlers.Chosen(input)", Chosen(input));
        Check("Handlers.ByHand(input)", ByHand(input));
        Check("Handlers.EitherHandler(input)", EitherHandler(input));
        // A native integer's digits are its target's width: four bytes on wasm32, eight on wasm64.
        var width = target == WasmTarget.Wasm64 ? 16 : 8;
        Check("$\"{(nint)(-input):X}|{(nuint)input:x4}|{(nuint)input,3:X}\"", new string('F', width - 2) + "D6|002a| 2A");
        // The decoder's message names the bytes it could not decode as upstream writes them.
        Check("Handlers.Decoded(new byte[] { 0x41, 0xFF, 0xC3 }).Contains(\"[FF]\") ? \"y\" : \"n\"", "y");

        Assert.Equal(count, Execute(checks.ToString(), count, optimize, target));

        void Check(string expression, string expected)
        {
            count++;
            checks.AppendLine(CultureInfo.InvariantCulture, $$"""if (({{expression}}) != {{Quote(expected)}}) return -{{count}};""");
        }
    }

    [Theory]
    [InlineData("$\"[{(byte)input:X2}]\"", true, false)]
    [InlineData("$\"{input,6:x}|{(long)input:X16}|{(nuint)input:x}\"", true, false)]
    [InlineData("new System.Text.StringBuilder().Append($\"[{(byte)input:X2}]\").ToString()", true, false)]
    [InlineData("new System.Text.StringBuilder().Append(System.Globalization.CultureInfo.InvariantCulture, $\"{input,4:x}\").ToString()", true, false)]
    [InlineData("string.Create(System.Globalization.CultureInfo.InvariantCulture, $\"{input:X2}\")", true, false)]
    // The decoder's message for bytes it cannot decode, upstream's $"[{b:X2}]" in a StringBuilder.
    [InlineData("Handlers.Decoded(new byte[] { 0x41, 0xFF })", true, false)]
    [InlineData("$\"{input:D4}\"", false, true)]
    [InlineData("string.Create(new IntegerFormatter(), $\"{input:X2}\")", false, true)]
    [InlineData("Handlers.Rebuilt(input)", false, true)]
    [InlineData("Handlers.Conditional(input)", false, true)]
    public void ConstantHexHolesReachNoFormatParser(string expression, bool rewritten, bool formatParser)
    {
        var reached = ReachedMethods($"public static int Run(int input) => ({expression}).Length;", optimize: true);

        Assert.Equal(rewritten, reached.Any(static method => method.StartsWith("System.Text.InterpolatedHexHoles::", StringComparison.Ordinal)));
        Assert.Equal(formatParser, reached.Any(static method => method is "System.Number::ParseFormatSpecifier" or "System.Number::FindSection"));
    }

    // Roslyn's Debug code builds a handler in its local as Release code does, so the rewrite reaches it too.
    [Fact]
    public void DebugCodeIsRewrittenAsReleaseCodeIs()
    {
        var reached = ReachedMethods(
            "public static int Run(int input) => ($\"[{(byte)input:X2}]\" + new System.Text.StringBuilder().Append($\"{input,3:x}\")).Length;",
            optimize: false);

        Assert.Contains("System.Text.InterpolatedHexHoles::AppendDefault", reached);
        Assert.Contains("System.Text.InterpolatedHexHoles::AppendBuilderAligned", reached);
        Assert.DoesNotContain(reached, static method => method is "System.Number::ParseFormatSpecifier" or "System.Number::FindSection");
    }

    // IL may push a handler's address from two instructions on two paths that meet at an append: that value has no one
    // producer, so its readers are unknown, and the handler's other hole, whose address is plain, keeps the handler's own
    // formatting too, which desktop's matches.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AHandlerAddressPushedOnTwoPathsKeepsTheHandlersFormatting(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("HexHoleJoin"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("HexHoleJoin.dll");
        var type = module.DefineType("HexHoleJoin.EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var handlerType = typeof(DefaultInterpolatedStringHandler);
        var il = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]).GetILGenerator();
        var handler = il.DeclareLocal(handlerType);
        var other = il.DefineLabel();
        var join = il.DefineLabel();
        il.Emit(OpCodes.Ldloca, handler);
        il.Emit(OpCodes.Ldc_I4_0);
        il.Emit(OpCodes.Ldc_I4_1);
        il.Emit(OpCodes.Call, handlerType.GetConstructor([typeof(int), typeof(int)])!);
        var append = handlerType.GetMethods().Single(static method => method.Name == nameof(DefaultInterpolatedStringHandler.AppendFormatted) &&
            method.IsGenericMethodDefinition && method.GetParameters() is [_, { ParameterType: var format }] && format == typeof(string))
            .MakeGenericMethod(typeof(int));
        il.Emit(OpCodes.Ldloca, handler);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldstr, "X2");
        il.Emit(OpCodes.Call, append);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Brtrue, other);
        il.Emit(OpCodes.Ldloca, handler);
        il.Emit(OpCodes.Br, join);
        il.MarkLabel(other);
        il.Emit(OpCodes.Ldloca, handler);
        il.MarkLabel(join);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldstr, "X2");
        il.Emit(OpCodes.Call, append);
        il.Emit(OpCodes.Ldloca, handler);
        il.Emit(OpCodes.Call, handlerType.GetMethod(nameof(DefaultInterpolatedStringHandler.ToStringAndClear))!);
        il.Emit(OpCodes.Ldstr, "2A2A");
        il.Emit(OpCodes.Call, typeof(string).GetMethod("op_Equality", [typeof(string), typeof(string)])!);
        il.Emit(OpCodes.Ret);
        type.CreateType();
        var path = Path.Combine(assets.Directory, "HexHoleJoin.dll");
        assembly.Save(path);

        var result = NetWasmCompiler.Compile(new(path, [assets.CoreLib], "HexHoleJoin.EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.Oz,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib")));

        Assert.Equal(1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd));
    }

    private static string Mixed(int value)
    {
        var builder = new StringBuilder();
        builder.Append(new IntegerFormatter(), $"{value:X2}");
        builder.Append(CultureInfo.InvariantCulture, $"|{value:X2}");
        builder.Append(new IntegerFormatter(), $"|{value,5:x}");
        return builder.ToString();
    }

    private static string DirectByHand(int value)
    {
        var handler = new System.Runtime.CompilerServices.DefaultInterpolatedStringHandler(1, 1, CultureInfo.InvariantCulture);
        handler.AppendFormatted(value, "X4");
        handler.AppendLiteral("|");
        return handler.ToStringAndClear();
    }

    private static string Conditional(int value)
    {
        IFormatProvider provider = CultureInfo.InvariantCulture;
        if (value > 40)
        {
            provider = new IntegerFormatter();
        }
        return string.Create(provider, $"{value:X4}|{(byte)value:x2}");
    }

    private static string ByHand(int value)
    {
        var handler = new DefaultInterpolatedStringHandler(0, 1, value > 40 ? new IntegerFormatter() : CultureInfo.InvariantCulture);
        handler.AppendFormatted(value, "X4");
        return handler.ToStringAndClear();
    }

    private static string EitherHandler(int value)
    {
        var first = new DefaultInterpolatedStringHandler(0, 1);
        var second = new DefaultInterpolatedStringHandler(0, 1);
        (value > 3 ? ref first : ref second).AppendFormatted(value, "x2");
        return first.ToStringAndClear() + "|" + second.ToStringAndClear();
    }

    private static string Chosen(int value) =>
        string.Create(value > 40 ? new IntegerFormatter() : CultureInfo.InvariantCulture, $"{value:X4}");

    private static string Rebuilt(int value)
    {
        var handler = new DefaultInterpolatedStringHandler(0, 1);
        Rebuild(ref handler);
        handler.AppendFormatted(value, "X4");
        return handler.ToStringAndClear();
    }

    private static void Rebuild(ref DefaultInterpolatedStringHandler handler)
    {
        handler.ToStringAndClear();
        handler = new DefaultInterpolatedStringHandler(0, 1, new IntegerFormatter());
    }

    private static List<string> ReachedMethods(string run, bool optimize)
    {
        using var assets = TestAssets.Create();
        var source = $$"""
            using System;
            {{Types}}
            public static class EntryPoint
            {
                {{run}}
            }
            """;
        var assembly = optimize
            ? assets.CompileOptimizedSource("InterpolatedHexHoleProbe", source)
            : assets.CompileSource("InterpolatedHexHoleProbe", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32));
        return
        [
            .. result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
                .Select(static body => $"{body.Method.DeclaringType.FullName}::{body.Method.Definition.Name}")
                .Distinct(StringComparer.Ordinal),
        ];
    }

    private static int Execute(string checks, int count, bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var source = $$"""
            using System;
            namespace InterpolatedHexHoleFixture;
            {{Types}}
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    {{checks}}
                    return {{count}};
                }
            }
            """;
        var assembly = optimize
            ? assets.CompileOptimizedSource("InterpolatedHexHoleFixture", source)
            : assets.CompileSource("InterpolatedHexHoleFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "InterpolatedHexHoleFixture.EntryPoint", "Run", [], Target: target));
        return ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 42, target, result.StaticDataEnd);
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private sealed class IntegerFormatter : IFormatProvider, ICustomFormatter
    {
        public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;
        public string Format(string? format, object? arg, IFormatProvider? formatProvider) => arg is int i ? "#" + i + format : null!;
    }
}
