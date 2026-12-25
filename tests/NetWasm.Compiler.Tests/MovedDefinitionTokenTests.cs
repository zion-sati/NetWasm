// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Metadata;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Hot reload keeps an edited assembly's tokens while its rows move, so no part of a compile may take a row for a token.
public sealed class MovedDefinitionTokenTests
{
    private const string Source = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;

        [AttributeUsage(AttributeTargets.All)]
        public sealed class MarkAttribute(int value) : Attribute
        {
            public int Value => value;
            public string Name { get; set; } = "";
            public int Field;
        }

        public enum Kind { None, Some = 5 }
        public interface IShape { int Area(); static abstract int Sides { get; } }
        [Mark(3, Name = "square", Field = 4)]
        public readonly struct Square(int side) : IShape
        {
            int IShape.Area() => side * side;
            public static int Sides => 4;
        }

        public class Hidden { private int _secret = 7; private static int Twice(int value) => value * 2; }

        public class Holder<T> where T : IShape, new()
        {
            private readonly Type _type = typeof(T);
            public string Name => _type.Name;
            public int Sides => T.Sides;
            public event Action? Changed;
            public void Raise() => Changed?.Invoke();
        }

        public static class Access
        {
            [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_secret")] public static extern ref int Secret(Hidden hidden);
            [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Twice")] public static extern int Twice(Hidden? hidden, int value);
        }

        public static class EntryPoint
        {
            private static readonly int[] Table = [3, 1, 4, 1, 5, 9, 2, 6, 5, 3, 5];

            private static async Task<int> Later(int value) { await Task.Yield(); return value + 1; }
            private static IEnumerable<int> Upto(int value) { for (var index = 0; index < value; index++) yield return index; }
            private static int Fail(int value) { try { throw new InvalidOperationException("x" + value); } catch (InvalidOperationException error) when (error.Message.Length > 1) { return error.Message.Length; } }

            public static unsafe int Run(int value)
            {
                var sum = Table[value % Table.Length] + new Holder<Square>().Sides + Fail(value) + (int)Enum.Parse<Kind>("Some");
                foreach (var item in Upto(value)) sum += item;
                delegate*<Hidden?, int, int> twice = &Access.Twice;
                sum += twice(null, value) + Access.Secret(new Hidden());
                var holder = new Holder<Square>();
                holder.Changed += () => sum += holder.Name.Length;
                holder.Raise();
                IShape shape = new Square(value);
                sum += shape.Area();
                var mark = (MarkAttribute)typeof(Square).GetCustomAttributes(typeof(MarkAttribute), false)[0];
                sum += mark.Value + mark.Name.Length + mark.Field;
                var matrix = new int[2, 2];
                matrix[1, 1] = sum;
                return matrix[1, 1] + (Later(value).IsCompleted ? 1 : 2);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    public void AProgramIsTheSameWhateverTokensItsDefinitionsHave(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var options = new CompilerOptions(assets.CompileUnsafeSource("MovedTokens", Source), [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: optimization);

        var plain = Compile(new ServiceCollection().AddNetWasmCompiler(), options);
        var services = new ServiceCollection().AddNetWasmCompiler();
        using var defaults = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        services.AddSingleton<IMetadataCompilationLoader>(new MovingLoader(defaults.GetRequiredService<IMetadataCompilationLoader>()));
        var moved = Compile(services, options);

        Assert.Equal(plain, moved);
    }

    private static byte[] Compile(IServiceCollection services, CompilerOptions options)
    {
        using var provider = services.BuildServiceProvider();
        return WithoutFunctionNames(provider.GetRequiredService<INetWasmCompiler>().Compile(options).ApplicationModule);
    }

    // The name section names an instantiation's method by its token, for whoever reads the module.
    private static byte[] WithoutFunctionNames(ReadOnlySpan<byte> module)
    {
        var kept = new List<byte>(module[..8].ToArray());
        for (var rest = module[8..]; !rest.IsEmpty;)
        {
            var (size, start) = (0, 1);
            do size |= (rest[start] & 0x7f) << 7 * (start - 1);
            while ((rest[start++] & 0x80) != 0);
            if (rest[0] != 0 || !rest[start..].StartsWith("\u0004name"u8)) kept.AddRange(rest[..(start + size)]);
            rest = rest[(start + size)..];
        }
        return [.. kept];
    }

    private sealed class MovingLoader(IMetadataCompilationLoader inner) : IMetadataCompilationLoader
    {
        public IMetadataCompilationLease Load(string entryAssemblyPath, IEnumerable<string> referencePaths,
            ImmutableDictionary<string, string>? referenceAssemblyAliases, IEnumerable<string>? metadataReferencePaths,
            IEnumerable<string>? originalContractReferencePaths, INativeImportBinder? nativeBinding,
            INativeVariadicCallPlanner? nativeVariadics, JavaScriptImportBinding? javaScriptBinding, IDefinitionAssigner? definitions) =>
            inner.Load(entryAssemblyPath, referencePaths, referenceAssemblyAliases, metadataReferencePaths, originalContractReferencePaths,
                nativeBinding, nativeVariadics, javaScriptBinding, new MovedTokens());
    }

    // Past any row, in order, so a row taken for a token names nothing.
    private sealed class MovedTokens : IDefinitionAssigner
    {
        public AssignedDefinitions Assign(AssemblyIdentity assembly, PEReader image, MetadataReader reader) => new(new(
            new[] { TableIndex.TypeDef, TableIndex.Field, TableIndex.MethodDef, TableIndex.Property, TableIndex.Event }
                .SelectMany(table => Enumerable.Range(1, reader.GetTableRowCount(table)).Select(row => (int)table << 24 | row))
                .ToDictionary(token => token, token => token + 0x40000)), DefinitionNames.Image);
    }
}
