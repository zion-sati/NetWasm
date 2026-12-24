// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A struct local loaded whole and duplicated, `ldloc t; dup; ldfld A; stloc a; <write t.B>; ldfld B`, as a
// deconstruction chains its copies, reads B from the copy the load took before the write. C# does not leave a write
// between the copies' reads, so the IL is built here, and desktop runs the same IL: each input's result is desktop's at
// every level, on both targets. Without the write between, the reads take the struct's split fields.
public sealed class DuplicatedWholeStructReadCompilationTests
{
    private const int Inputs = 2;

    public static TheoryData<FinalWasmOptimization, WasmTarget> Levels
    {
        get
        {
            var levels = new TheoryData<FinalWasmOptimization, WasmTarget>();
            foreach (var level in Enum.GetValues<FinalWasmOptimization>())
            {
                levels.Add(level, WasmTarget.Wasm32);
                levels.Add(level, WasmTarget.Wasm64);
            }
            return levels;
        }
    }

    [Theory]
    [MemberData(nameof(Levels))]
    public void ACopysFieldReadPastAWriteToItsLocalReadsTheCopy(FinalWasmOptimization level, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = Path.Combine(assets.Directory, "DuplicatedRead.dll");
        File.WriteAllBytes(assembly, Build());
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run",
            [new("run", "EntryPoint", "Run")], Target: target, Optimization: level,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty
                .Add("System.Private.CoreLib", "NetWasm.CoreLib").Add("System.Runtime", "NetWasm.CoreLib")));

        var outcomes = Enumerable.Range(0, Inputs)
            .Select(input => ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target,
                result.StaticDataEnd))
            .ToArray();

        Assert.Equal(Desktop.Value, outcomes);
    }

    // Desktop's results: input 0 writes between the copies' reads (B read from the copy is 2, the local's B is 99),
    // input 1 does not.
    private static readonly Lazy<int[]> Desktop = new(static () =>
    {
        var context = new AssemblyLoadContext("DuplicatedRead.Desktop", isCollectible: true);
        try
        {
            var run = context.LoadFromStream(new MemoryStream(Build())).GetType("EntryPoint")!.GetMethod("Run")!;
            int[] outcomes = [.. Enumerable.Range(0, Inputs).Select(input => (int)run.Invoke(null, [input])!)];
            Assert.Equal([990000 + 7 * 100 + 2, 20000 + 8 * 100 + 2], outcomes);
            return outcomes;
        }
        finally
        {
            context.Unload();
        }
    });

    // struct Pair { public int A, B; }
    // static int Run(int input): input 0 reads with the write between, any other input without it.
    // static int Read(int input) (written): Pair t; t.A = input + 7; t.B = 2;
    //   ldloc t; dup; ldfld A; stloc a; ldloca t; ldc 99; stfld B; ldfld B; ldloc a; ldc 100; mul; add;
    //   ldloca t; ldfld B; ldc 10000; mul; add
    // static int Kept(int input): the same without the write, so the local's B is still 2.
    private static byte[] Build()
    {
        var assembly = new PersistedAssemblyBuilder(new AssemblyName("DuplicatedRead"), typeof(object).Assembly);
        var module = assembly.DefineDynamicModule("DuplicatedRead.dll");
        var pairType = module.DefineType("Pair", TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.SequentialLayout,
            typeof(ValueType));
        var a = pairType.DefineField("A", typeof(int), FieldAttributes.Public);
        var b = pairType.DefineField("B", typeof(int), FieldAttributes.Public);
        var pair = pairType.CreateType();
        var type = module.DefineType("EntryPoint", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);
        var written = Read(type, "Written", pair, a, b, write: true);
        var kept = Read(type, "Kept", pair, a, b, write: false);

        var run = type.DefineMethod("Run", MethodAttributes.Public | MethodAttributes.Static, typeof(int), [typeof(int)]);
        var code = run.GetILGenerator();
        var other = code.DefineLabel();
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Brtrue, other);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Call, written);
        code.Emit(OpCodes.Ret);
        code.MarkLabel(other);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Call, kept);
        code.Emit(OpCodes.Ret);
        type.CreateType();

        using var stream = new MemoryStream();
        assembly.Save(stream);
        return stream.ToArray();
    }

    private static MethodBuilder Read(TypeBuilder type, string name, Type pair, FieldInfo a, FieldInfo b, bool write)
    {
        var method = type.DefineMethod(name, MethodAttributes.Private | MethodAttributes.Static, typeof(int), [typeof(int)]);
        method.SetImplementationFlags(MethodImplAttributes.NoInlining);
        var code = method.GetILGenerator();
        var t = code.DeclareLocal(pair);
        var first = code.DeclareLocal(typeof(int));
        code.Emit(OpCodes.Ldloca, t);
        code.Emit(OpCodes.Initobj, pair);
        code.Emit(OpCodes.Ldloca, t);
        code.Emit(OpCodes.Ldarg_0);
        code.Emit(OpCodes.Ldc_I4_7);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Stfld, a);
        code.Emit(OpCodes.Ldloca, t);
        code.Emit(OpCodes.Ldc_I4_2);
        code.Emit(OpCodes.Stfld, b);
        code.Emit(OpCodes.Ldloc, t);
        code.Emit(OpCodes.Dup);
        code.Emit(OpCodes.Ldfld, a);
        code.Emit(OpCodes.Stloc, first);
        if (write)
        {
            code.Emit(OpCodes.Ldloca, t);
            code.Emit(OpCodes.Ldc_I4, 99);
            code.Emit(OpCodes.Stfld, b);
        }
        code.Emit(OpCodes.Ldfld, b);
        code.Emit(OpCodes.Ldloc, first);
        code.Emit(OpCodes.Ldc_I4, 100);
        code.Emit(OpCodes.Mul);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Ldloca, t);
        code.Emit(OpCodes.Ldfld, b);
        code.Emit(OpCodes.Ldc_I4, 10000);
        code.Emit(OpCodes.Mul);
        code.Emit(OpCodes.Add);
        code.Emit(OpCodes.Ret);
        return method;
    }
}
