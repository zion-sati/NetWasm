// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A listed call calls the method the list names instead: in plain, generic, lambda, iterator and async bodies, for a
// constructor and for a static method, and the replaced code leaves the program.
public sealed class CallReplacementCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachListedCallCallsItsReplacement(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var (library, fast, app) = Compile(assets);

        var plain = NetWasmCompiler.Compile(Options(assets, library, fast, app, target));
        var replaced = NetWasmCompiler.Compile(Options(assets, library, fast, app, target) with
        {
            CallReplacements = [.. Sites(app, "Widget", ".ctor", fast, "Create"), .. Sites(app, "Counter", "Slowly", fast, "Quickly")],
        });

        Assert.Equal(1111111, Run(plain, assets, target));
        Assert.Equal(2222222, Run(replaced, assets, target));
        Assert.True(Reaches(plain, "Slowly"));
        Assert.False(Reaches(replaced, "Slowly"));
        Assert.False(Reaches(plain, "Quickly"));
        Assert.True(Reaches(replaced, "Quickly"));
    }

    [Fact]
    public void AListForAnotherBuildFailsTheCompile()
    {
        using var assets = TestAssets.Create();
        var (library, fast, app) = Compile(assets);
        var site = Sites(app, "Widget", ".ctor", fast, "Create")[0];

        var error = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(Options(assets, library, fast, app, WasmTarget.Wasm32) with
        {
            CallReplacements = [site with { Caller = site.Caller with { ModuleVersion = Guid.NewGuid() } }],
        }));

        Assert.Equal(DiagnosticCode.InvalidCallReplacement, error.Diagnostic.Code);
    }

    private static bool Reaches(CompilationResult result, string name) =>
        result.Program.Methods.Values.Any(body => body.Method.Definition.Name == name);

    private static int Run(CompilationResult compilation, TestAssets assets, WasmTarget target) =>
        ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 0, target, compilation.StaticDataEnd);

    private static CompilerOptions Options(TestAssets assets, string library, string fast, string app, WasmTarget target) =>
        new(app, [library, fast, assets.CoreLib], "ReplacedCalls.EntryPoint", "Run", [], target);

    private static (string Library, string Fast, string App) Compile(TestAssets assets)
    {
        var library = assets.CompileSource("ReplacedCallsLibrary", """
            namespace ReplacedCalls;
            public class Widget
            {
                public int Value;
                public Widget(int value) => Value = value;
            }
            public static class Counter
            {
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                public static int Slowly(int value) => value;
            }
            """);
        var fast = assets.CompileSource("ReplacedCallsFast", """
            namespace ReplacedCalls;
            public static class Fast
            {
                public static Widget Create(int value) { var made = new Widget(0); made.Value = value * 2; return made; }
                [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
                public static int Quickly(int value) => value * 2;
            }
            """, library);
        var app = assets.CompileSource("ReplacedCallsApp", """
            using System;
            using System.Collections.Generic;
            using System.Threading.Tasks;
            namespace ReplacedCalls;
            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    Func<int, int> lambda = value => new Widget(value).Value + Counter.Slowly(value * 10);
                    var sum = new Widget(1).Value + Counter.Slowly(10) + lambda(100) + Generic("text", 10000);
                    foreach (var item in Iterate()) sum += item;
                    return sum + Async().GetAwaiter().GetResult();
                }
                private static int Generic<T>(T value, int number) => value is null ? 0 : new Widget(number).Value;
                private static IEnumerable<int> Iterate() { yield return new Widget(100000).Value; }
                private static async Task<int> Async() { await Task.CompletedTask; return Counter.Slowly(1000000); }
            }
            """, library);
        return (library, fast, app);
    }

    // Every call of the type's method in the assembly, each to be the one method of that name in the target assembly.
    private static CallReplacement[] Sites(string assembly, string type, string method, string target, string replacement)
    {
        using var image = new PEReader(File.OpenRead(assembly));
        using var targetImage = new PEReader(File.OpenRead(target));
        var reader = image.GetMetadataReader();
        var targetReader = targetImage.GetMetadataReader();
        var called = reader.MemberReferences.Single(handle => reader.GetMemberReference(handle) is var member &&
            reader.GetString(member.Name) == method && member.Parent.Kind == HandleKind.TypeReference &&
            reader.GetString(reader.GetTypeReference((TypeReferenceHandle)member.Parent).Name) == type);
        var instead = Method(targetReader, targetReader.MethodDefinitions.Single(handle =>
            targetReader.GetString(targetReader.GetMethodDefinition(handle).Name) == replacement));
        var sites = new List<CallReplacement>();
        foreach (var handle in reader.MethodDefinitions)
        {
            if (reader.GetMethodDefinition(handle).RelativeVirtualAddress is not (not 0 and var address))
                continue;
            var code = image.GetMethodBody(address).GetILBytes()!;
            for (var offset = 0; offset + 5 <= code.Length; offset++)
                if (code[offset] is 0x28 or 0x73 && BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(offset + 1)) == MetadataTokens.GetToken(called))
                    sites.Add(new(Method(reader, handle), offset, instead));
        }
        Assert.NotEmpty(sites);
        return [.. sites];
    }

    private static CallReplacementMethod Method(MetadataReader reader, MethodDefinitionHandle handle) => new(
        reader.GetString(reader.GetAssemblyDefinition().Name),
        reader.GetGuid(reader.GetModuleDefinition().Mvid),
        MetadataTokens.GetToken(handle));
}
