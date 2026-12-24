// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Runtime.Pack.Composition;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;
using NetWasm.Runtime.Pack.Tests.TestSupport;
using NetWasm.TestInfrastructure;

namespace NetWasm.Runtime.Pack.Tests.Integration;

public sealed class NativeManagedExecutionIntegrationTests
{
    private static readonly int[] ExpectedInvocationValues = [42, 42];
    private static readonly int[] ExpectedNamedCallbackInvocationValues = [-100, 35];
    private static readonly int[] ExpectedCallbackOnlyInvocationValues = [1, 137];
    private static readonly string[] ToolNames = ["node", "wasm-ld", "wasm-opt"];
    // A desktop build's System.Runtime is CoreLib; its System.Runtime.InteropServices is NetWasm.App's, which forwards
    // what CoreLib defines and defines the rest (the ComTypes structures among them).
    private static readonly ImmutableDictionary<string, string> DesktopAliases =
        ImmutableDictionary<string, string>.Empty.Add("System.Runtime", "NetWasm.CoreLib");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeManagedIntegration")]
    public void ExecutesOrdinaryManagedNativeCallsAgainstRealArchivesBeforeAndAfterOptimization(string target, bool lto)
        => Execute(target, lto, generated: false);

    // Archives that need Emscripten's runtime support link and run: Wasm setjmp/longjmp, C++ exceptions thrown,
    // caught and rethrown, and the C library's clocks and entropy, with exception handling in the exnref encoding and
    // in the legacy one that the link translates.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeInteropIntegration")]
    public void ExecutesArchivesThatNeedEmscriptensRuntimeSupport(string target, bool legacyExceptions)
        => Execute(target, lto: false, generated: false, nativeRuntime: true, legacyExceptions: legacyExceptions);

    // An archive built with -msimd128, whose summing loops clang vectorizes, links,
    // optimizes and runs as the scalar one does (NetWasm#200).
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeSimdIntegration")]
    public void ExecutesManagedNativeCallsIntoArchivesThatUseSimd(string target, bool lto)
        => Execute(target, lto, generated: false, simd: true);

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeGeneratedIntegration")]
    public void ExecutesStockGeneratedNativeCallsAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true);

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    [Trait("Category", "NativeAggregateIntegration")]
    public void ExecutesStockGeneratedAggregateCallsAfterDesktopOracle(string target)
        => Execute(target, lto: false, generated: true, aggregates: true);

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeAggregateProfileIntegration")]
    public void ExecutesQualifiedAggregateProfileAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, aggregates: true, aggregateProfile: true);

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeArrayUtf8Integration")]
    public void ExecutesStockGeneratedCountedArraysAndUtf8AfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, arraysUtf8: true);

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeSafeHandleIntegration")]
    public void ExecutesStockGeneratedSafeHandleBorrowingAndOwnershipAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, safeHandles: true);

    // Raw DllImports that take desktop .NET's runtime marshalling of handles, HandleRefs and arrays of blittable
    // elements: the compiler gives each a marshalling stub.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeRawMarshallingIntegration")]
    public void ExecutesRawHandleAndArrayMarshallingAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, rawMarshalling: true);

    // Raw DllImports whose strings by reference, StringBuilders, arrays of bool, char, strings and structs, and structs with strings convert.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeConvertedMarshallingIntegration")]
    public void ConvertsStringsBuildersAndArraysAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, convertedMarshalling: true);

    // SetLastError on DllImport and LibraryImport: the C library's errno, its own numbers and text, through
    // plain and converted signatures. The C file names Linux's errors, which macOS's errno.h does not all have.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeLastErrorIntegration")]
    public void KeepsTheNativeErrnoOfImportsThatSetLastErrorAfterDesktopOracle(string target, bool lto)
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "macOS's errno.h lacks some of Linux's names.");
        Execute(target, lto, generated: true, lastErrors: true);
    }

    // Native functions the program gets only as pointers, called through delegates (Marshal.GetDelegateForFunctionPointer).
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeDelegateIntegration")]
    public void CallsNativePointersThroughDelegatesAfterDesktopOracle(string target, bool lto)
        => Execute(target, lto, generated: true, nativeDelegates: true);

    // C variadic functions called through fixed-signature overloads, as SQLitePCLRaw calls sqlite3_config: the
    // archive's Wasm objects, or its LLVM bitcode under LTO, give each function its type, and every overload passes its
    // variadic arguments in a buffer laid out as Wasm's C ABI lays them out, so all of them share one import.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeVariadicIntegration")]
    public void ExecutesVariadicCallsThroughFixedSignatureOverloadsAfterDesktopOracle(string target, bool lto)
    {
        // The desktop oracle calls the variadic C function through fixed-signature overloads, which Apple's arm64
        // calling convention breaks: it passes variadic arguments on the stack, the overloads in registers, so
        // desktop .NET itself reads garbage there (sum(3, 10, 20, 30) returned 1965122605). Linux and Windows pass
        // them alike.
        Assert.SkipWhen(
            OperatingSystem.IsMacOS() && System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
                System.Runtime.InteropServices.Architecture.Arm64,
            "Desktop .NET cannot call a variadic C function through a fixed signature on Apple arm64.");
        Execute(target, lto, generated: true, variadic: true);
    }

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeCallbackIntegration")]
    public void ExecutesCompilerProducedStaticCallbacksThroughRealArchive(
        string target,
        bool lto)
        => Execute(target, lto, generated: true, callbacks: true);

    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeNamedCallbackIntegration")]
    public void ExecutesNamedManagedEntryThroughRealArchive(string target, bool lto)
        => Execute(
            target,
            lto,
            generated: false,
            namedCallbacks: true);

    // Issue 226: calls through unmanaged function pointers, to native functions and to
    // [UnmanagedCallersOnly] methods, run through the linked native function table.
    [Theory]
    [InlineData("wasm32", false)]
    [InlineData("wasm32", true)]
    [InlineData("wasm64", false)]
    [InlineData("wasm64", true)]
    [Trait("Category", "NativeUnmanagedCallIntegration")]
    public void ExecutesUnmanagedFunctionPointerCallsThroughRealArchive(string target, bool lto)
        => Execute(target, lto, generated: false, unmanagedCalls: true);

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    [Trait("Category", "NativeCallbackOnlyIntegration")]
    public void ExecutesCallbackOnlyOutputWithoutNativeProviders(string target)
        => Execute(
            target,
            lto: false,
            generated: false,
            callbackOnly: true);

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    [Trait("Category", "NativeCallbackFailureIntegration")]
    public void PreservesFirstAndCachedInitializerFailureAcrossCallbackBoundaries(
        string target)
        => Execute(
            target,
            lto: false,
            generated: false,
            callbackFailure: true);

    private static void Execute(string target, bool lto, bool generated, bool aggregates = false,
        bool aggregateProfile = false, bool arraysUtf8 = false, bool safeHandles = false, bool rawMarshalling = false,
        bool variadic = false,
        bool callbacks = false,
        bool namedCallbacks = false,
        bool callbackOnly = false,
        bool callbackFailure = false,
        bool simd = false,
        bool unmanagedCalls = false,
        bool nativeRuntime = false,
        bool legacyExceptions = false,
        bool lastErrors = false,
        bool convertedMarshalling = false,
        bool nativeDelegates = false)
    {
        var providerlessCallbacks = callbackOnly || callbackFailure;
        using var temporary = new TemporaryDirectory();
        using var assets = TestAssets.Create();
        var root = Environment.GetEnvironmentVariable("NETWASM_NATIVE_INTEROP_EVIDENCE_ROOT") ?? temporary.Path;
        var cell = Path.Combine(root, target + (lto ? "-lto" : "-object") + (generated ? "-generated" : "") +
            (aggregateProfile ? "-aggregate-profile" : aggregates ? "-aggregates" : ""));
        if (arraysUtf8)
        {
            cell += "-arrays-utf8";
        }
        if (safeHandles)
        {
            cell += "-safe-handles";
        }
        if (rawMarshalling)
        {
            cell += "-raw-marshalling";
        }
        if (variadic)
        {
            cell += "-variadic";
        }
        if (lastErrors)
        {
            cell += "-last-errors";
        }
        if (convertedMarshalling)
        {
            cell += "-converted-marshalling";
        }
        if (nativeDelegates)
        {
            cell += "-native-delegates";
        }
        if (callbacks)
        {
            cell += "-callbacks";
        }
        if (namedCallbacks)
        {
            cell += "-named-callbacks";
        }
        if (callbackOnly)
        {
            cell += "-callback-only";
        }
        if (callbackFailure)
        {
            cell += "-callback-failure";
        }
        if (simd)
        {
            cell += "-simd";
        }
        if (unmanagedCalls)
        {
            cell += "-unmanaged-calls";
        }
        if (nativeRuntime)
        {
            cell += legacyExceptions ? "-native-runtime-legacy-eh" : "-native-runtime";
        }
        Assert.False(Directory.Exists(cell));
        Directory.CreateDirectory(cell);
        var hostTools = RequiredDirectory("NETWASM_NATIVE_INTEROP_HOST_TOOLS_ROOT");
        var toolchain = RequiredDirectory("NETWASM_NATIVE_INTEROP_TOOLCHAIN_ROOT");
        var emsdk = providerlessCallbacks ? null : RequiredDirectory("NETWASM_EMSDK_ROOT");
        var suffix = OperatingSystem.IsWindows() ? ".exe" : "";
        var tools = Path.Combine(hostTools, "tools", "bin");
        var producerTools = providerlessCallbacks
            ? null
            : Path.Combine(emsdk!, "upstream", "bin");
        var commands = new CommandInvoker(new ToolOutputExcerptFormatter());
        var nativeSource = providerlessCallbacks
            ? null
            : Path.Combine(
                AppContext.BaseDirectory,
                "IntegrationAssets",
                nativeRuntime ? "native-runtime-mule.c" : nativeDelegates ? "native-delegate-mule.c" : convertedMarshalling ? "native-converted-mule.c" : lastErrors ? "native-last-error-mule.c" : namedCallbacks ? "named-callback-mule.c" : "native-mule.c");
        var objectPath = Path.Combine(cell, "mule.o");
        var archive = Path.Combine(cell, "libmule.a");
        if (!providerlessCallbacks)
        {
            var compile = ImmutableArray.Create("--target=" + target + "-unknown-emscripten", "-O2", "-ffreestanding",
                "-ffunction-sections", "-fdata-sections", "-c", nativeSource!, "-o", objectPath);
            if (lto) compile = compile.Add("-flto");
            if (lastErrors || convertedMarshalling || nativeDelegates)
            {
                compile = compile.AddRange("-isystem",
                    Path.Combine(emsdk!, "upstream", "emscripten", "cache", "sysroot", "include"));
            }
            if (simd) compile = compile.Add("-msimd128");
            // Emscripten's flags for Wasm exception handling and setjmp/longjmp, in either encoding.
            ImmutableArray<string> exceptions = ["-fwasm-exceptions", "-mllvm", "-wasm-enable-eh", "-mllvm", "-wasm-enable-sjlj",
                "-mllvm", "-wasm-use-legacy-eh=" + (legacyExceptions ? "1" : "0")];
            if (nativeRuntime) compile = compile.AddRange(exceptions);
            commands.Invoke(new(Path.Combine(producerTools!, "clang" + suffix), compile, Path.Combine(cell, "produce.log")));
            ImmutableArray<string> members = [objectPath];
            if (nativeRuntime)
            {
                var cxxObject = Path.Combine(cell, "mule-cxx.o");
                commands.Invoke(new(Path.Combine(producerTools!, "clang++" + suffix),
                    ["--target=" + target + "-unknown-emscripten", "-O2", "-ffreestanding", "-nostdinc++", "-c",
                        Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "native-runtime-mule.cpp"), "-o", cxxObject,
                        .. exceptions], Path.Combine(cell, "produce-cxx.log")));
                members = members.Add(cxxObject);
            }
            commands.Invoke(new(Path.Combine(producerTools!, "llvm-ar" + suffix), ["rcs", archive, .. members], Path.Combine(cell, "archive.log")));
            if (simd && !lto)
            {
                var disassembly = Path.Combine(cell, "mule.disassembly.txt");
                commands.Invoke(new(Path.Combine(producerTools!, "llvm-objdump" + suffix), ["-d", objectPath], disassembly));
                Assert.Contains("v128.load", File.ReadAllText(disassembly), StringComparison.Ordinal);
            }
        }
        var sourcePath = Path.Combine(AppContext.BaseDirectory, "IntegrationAssets",
            nativeRuntime ? "NativeRuntimeMule.cs.txt" :
            unmanagedCalls ? "UnmanagedCallNativeMule.cs.txt" :
            callbackFailure ? "CallbackFailureNativeMule.cs.txt" :
                callbackOnly ? "CallbackOnlyNativeMule.cs.txt" :
                namedCallbacks ? "NamedCallbackNativeMule.cs.txt" :
                callbacks ? "CallbackNativeMule.cs.txt" : safeHandles ? "SafeHandleNativeMule.cs.txt" :
                rawMarshalling ? "RawMarshallingNativeMule.cs.txt" :
                variadic ? "VariadicNativeMule.cs.txt" :
                lastErrors ? "LastErrorNativeMule.cs.txt" :
                nativeDelegates ? "NativeDelegateNativeMule.cs.txt" :
                convertedMarshalling ? "ConvertedMarshallingNativeMule.cs.txt" :
                arraysUtf8 ? "ArrayUtf8NativeMule.cs.txt" :
                aggregateProfile ? "AggregateProfileNativeMule.cs.txt" : aggregates ? "AggregateNativeMule.cs.txt" :
                generated ? "GeneratedNativeMule.cs.txt" : "NativeMule.cs.txt");
        var source = File.ReadAllText(sourcePath);
        var wasmTarget = target == "wasm64" ? WasmTarget.Wasm64 : WasmTarget.Wasm32;
        var runtimeAssets = Environment.GetEnvironmentVariable("NETWASM_NATIVE_INTEROP_RUNTIME_ASSETS_ROOT") is null
            ? Path.Combine(assets.Root, "src", "NetWasm.Runtime.Pack", "runtime")
            : RequiredDirectory("NETWASM_NATIVE_INTEROP_RUNTIME_ASSETS_ROOT");
        var coreLib = Path.Combine(cell, "NetWasm.CoreLib.dll");
        File.Copy(assets.CoreLib, coreLib);
        if (nativeSource is not null)
        {
            File.Copy(nativeSource, Path.Combine(cell, "native-mule.c"));
        }
        var inputDirectory = Path.Combine(cell, "inputs");
        Directory.CreateDirectory(inputDirectory);
        foreach (var path in Directory.GetFiles(AppContext.BaseDirectory, "NetWasm.*.dll"))
            File.Copy(path, Path.Combine(inputDirectory, Path.GetFileName(path)));
        File.Copy(Path.Combine(runtimeAssets, "runtime-pack.json"), Path.Combine(inputDirectory, "runtime-pack.json"));
        File.Copy(Path.Combine(runtimeAssets, "runtime-policy.json"), Path.Combine(inputDirectory, "runtime-policy.json"));
        var runtimeWitSource = Path.Combine(assets.Root, "src", "NetWasm.Runtime", "wit");
        var runtimeWit = Path.Combine(inputDirectory, "runtime-wit");
        foreach (var path in Directory.GetFiles(runtimeWitSource, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(runtimeWit, Path.GetRelativePath(runtimeWitSource, path));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(path, copy);
        }
        foreach (var optimizedCil in new[] { false, true })
        {
            var run = Path.Combine(cell, optimizedCil ? "release-cil" : "debug-cil");
            Directory.CreateDirectory(run);
            string assembly;
            try
            {
                assembly = generated
                    ? CompileAndExecuteDesktopOracle(assets.Root, run, sourcePath, nativeSource!, optimizedCil, commands,
                        runtimeMarshalling: rawMarshalling || variadic || lastErrors || convertedMarshalling || nativeDelegates,
                        generatesSources: !rawMarshalling && !variadic && !convertedMarshalling && !nativeDelegates)
                    : optimizedCil
                        ? assets.CompileOptimizedUnsafeSource("NativeMuleOptimized", source)
                        : assets.CompileUnsafeSource("NativeMuleDebug", source);
            }
            catch (RoslynCompilationException error)
            {
                File.WriteAllText(Path.Combine(run, "roslyn-codes.json"), JsonSerializer.Serialize(error.DiagnosticCodes));
                throw;
            }
            var managedInput = Path.Combine(run, "managed-input.dll");
            File.Copy(assembly, managedInput);
            File.Copy(sourcePath, Path.Combine(run, "managed-input.cs"));
            assembly = managedInput;
            var compilation = NetWasmCompiler.Compile(new(assembly,
                [.. TestAssets.WithFrameworkReferences(assembly, [coreLib])], "NativeMule.EntryPoint", "Run", [], wasmTarget,
                DiagnosticTracePath: Path.Combine(run, "compiler-trace.json"), DiagnosticLogPath: Path.Combine(run, "compiler.log"),
                ReferenceAssemblyAliases: generated ? DesktopAliases : null)
            {
                NativeArchives = variadic ? [("mule", archive)] : [],
            });
            Assert.Equal(providerlessCallbacks ? 0 : variadic ? 2 : lastErrors ? 12 : nativeDelegates ? 9 : convertedMarshalling ? 18 : nativeRuntime ? 9 : unmanagedCalls ? 10 : namedCallbacks ? 1 : callbacks ? 15 : safeHandles ? 7 : rawMarshalling ? 53 : arraysUtf8 ? 7 :
                    aggregateProfile ? 19 : aggregates ? 4 : 14,
                compilation.NativeImports.Length);
            Assert.DoesNotContain(compilation.NativeImports, import => import.LibraryName == "unused");
            var application = Path.Combine(run, "application.wasm");
            File.WriteAllBytes(application, compilation.ApplicationModule);
            var callbackObject = Path.Combine(run, "application.callbacks.o");
            if (unmanagedCalls)
            {
                // One trampoline per C ABI signature: (int)->int for twice and Triple, the
                // aggregate swap's (result, argument) pointers, mix and Mark; scale and Half's
                // floats, narrow's extended integers, sum's pointer and the one-double struct,
                // which travels as a double. Every other convention shares these signatures.
                // Twelve [UnmanagedCallersOnly] methods have their addresses taken, Add among them, four of them
                // taking or returning structs: a pair's (pointer)->int and (result pointer, int, int), and a wrapped
                // double's (double, int)->double.
                var support = Assert.IsType<WasmNativeCallbackSupportArtifact>(compilation.NativeCallbackSupport);
                Assert.Equal(12, support.Callbacks.Length);
                Assert.Equal(["netwasm_calli_dd", "netwasm_calli_ddi", "netwasm_calli_didl", "netwasm_calli_ff",
                        "netwasm_calli_fff", "netwasm_calli_ii", "netwasm_calli_iii", "netwasm_calli_ip",
                        "netwasm_calli_lpi", "netwasm_calli_vi", "netwasm_calli_vpii", "netwasm_calli_vpp"],
                    support.Trampolines);
                Assert.Equal([.. support.Callbacks.Select(callback => callback.RuntimeGetterExportName!),
                    .. support.Trampolines], support.TemporaryRuntimeExports);
                File.WriteAllBytes(callbackObject, support.ObjectBytes);
            }
            else if (rawMarshalling)
            {
                // Calls through unmanaged function pointers whose stubs marshal a bool, char, string or struct that
                // holds a bool reach three C ABI signatures: (int)->int for a BOOL or ANSI char, (pointer)->int for a
                // string or a struct's copy, and a struct result written through its leading pointer.
                var support = Assert.IsType<WasmNativeCallbackSupportArtifact>(compilation.NativeCallbackSupport);
                Assert.Empty(support.Callbacks);
                Assert.Equal(["netwasm_calli_ii", "netwasm_calli_ip", "netwasm_calli_vpii"], support.Trampolines);
                Assert.Equal(support.Trampolines, support.TemporaryRuntimeExports);
                File.WriteAllBytes(callbackObject, support.ObjectBytes);
            }
            else if (nativeDelegates)
            {
                // A delegate's stub calls its pointer as an unmanaged function pointer is called: one trampoline for each C
                // ABI signature of the seventeen delegate types. The five that native code calls have a callback each, and one more
                // finds which of them a pointer means, which their signatures' trampolines ask.
                var support = Assert.IsType<WasmNativeCallbackSupportArtifact>(compilation.NativeCallbackSupport);
                Assert.Equal(6, support.Callbacks.Length);
                Assert.Equal(["netwasm_calli_ddfl", "netwasm_calli_i", "netwasm_calli_ii", "netwasm_calli_iii", "netwasm_calli_iip",
                    "netwasm_calli_ip", "netwasm_calli_ipi", "netwasm_calli_p", "netwasm_calli_ppip", "netwasm_calli_v", "netwasm_calli_vp", "netwasm_calli_vpipp", "netwasm_calli_vpp"], support.Trampolines);
                Assert.Equal(["netwasm_calli_iii", "netwasm_calli_iip", "netwasm_calli_ppip", "netwasm_calli_vpipp", "netwasm_calli_vpp"], support.AskingTrampolines);
                Assert.Equal([.. support.Callbacks.Select(callback => callback.RuntimeGetterExportName!), .. support.Trampolines],
                    support.TemporaryRuntimeExports);
                File.WriteAllBytes(callbackObject, support.ObjectBytes);
            }
            else if (callbacks || namedCallbacks || providerlessCallbacks)
            {
                var support = Assert.IsType<WasmNativeCallbackSupportArtifact>(compilation.NativeCallbackSupport);
                Assert.Equal(namedCallbacks || providerlessCallbacks ? 1 : 16, support.Callbacks.Length);
                if (namedCallbacks || providerlessCallbacks)
                {
                    var callback = Assert.Single(support.Callbacks);
                    var exportName = callbackFailure
                        ? "native_mule_callback_failure"
                        : callbackOnly
                            ? "native_mule_callback_only"
                            : "native_mule_managed_entry";
                    Assert.Equal(exportName, callback.NativeSymbol);
                    Assert.Equal(exportName, callback.ApplicationExportName);
                    Assert.Null(callback.RuntimeGetterExportName);
                    Assert.Empty(support.TemporaryApplicationExports);
                    Assert.Empty(support.TemporaryRuntimeExports);
                    Assert.Contains(
                        exportName,
                        WasmModuleInspection.ReadExportNames(compilation.ApplicationModule));
                }
                File.WriteAllBytes(callbackObject, support.ObjectBytes);
            }
            else
            {
                Assert.Null(compilation.NativeCallbackSupport);
            }
            var layout = Path.Combine(run, "runtime-layout.json");
            object layoutEvidence = compilation.NativeCallbackSupport is { } callbackSupport
                ? new
                {
                    schemaVersion = 4,
                    target,
                    applicationStaticDataEnd = compilation.StaticDataEnd,
                    managedExecutableEntryPoint = (object?)null,
                    importModules = Array.Empty<string>(),
                    runtimeFeatures = compilation.RuntimeFeatures,
                    nativeImports = compilation.NativeImports,
                    nativeCallbackSupport = new
                    {
                        fileName = Path.GetFileName(callbackObject),
                        callbackSupport.Sha256,
                        callbackSupport.Callbacks,
                        callbackSupport.TemporaryApplicationExports,
                        callbackSupport.TemporaryRuntimeExports,
                        callbackSupport.Trampolines,
                        callbackSupport.AskingTrampolines,
                    },
                }
                : new
                {
                    schemaVersion = 3,
                    target,
                    applicationStaticDataEnd = compilation.StaticDataEnd,
                    managedExecutableEntryPoint = (object?)null,
                    importModules = Array.Empty<string>(),
                    runtimeFeatures = compilation.RuntimeFeatures,
                    nativeImports = compilation.NativeImports,
                };
            File.WriteAllText(layout, JsonSerializer.Serialize(layoutEvidence, JsonOptions));
            var manifestPath = Path.Combine(run, "interop.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(compilation.InteropManifest, JsonOptions));
            var request = new RuntimeMaterializationRequest(Path.Combine(runtimeAssets, "runtime-pack.json"), layout, runtimeAssets,
                Path.Combine(tools, "wasm-ld" + suffix), Path.Combine(tools, "wasm-opt" + suffix), Path.Combine(tools, "node" + suffix),
                Path.Combine(toolchain, "tools", "wasm-tools", "run-wasm-tools.mjs"),
                Path.Combine(toolchain, "tools", "wasm-tools", "wasm-tools.wasm"),
                Path.Combine(run, "runtime.wasm"), Path.Combine(run, "logs"), Path.Combine(run, "cache"), target,
                RuntimeWasmOptimization.None, 1_048_576, null,
                new("source", "source", "source", "source", "qualified-host-tools", "0.5.0", "pinned", "pinned", "pinned", "pinned"))
            {
                GarbageCollector = Environment.GetEnvironmentVariable("NETWASM_NATIVE_INTEROP_GARBAGE_COLLECTOR"),
                NativeLibraries = providerlessCallbacks
                    ? []
                    : [new("mule", target, archive), new("unused", target, Path.Combine(cell, "missing-unused.a"))],
                NativeCallbackObjectPath = callbacks || namedCallbacks || providerlessCallbacks || unmanagedCalls || rawMarshalling || nativeDelegates
                    ? callbackObject
                    : null,
            };
            var runtime = RuntimeMaterializationComposition.Create().Materialize(request);
            if (request.GarbageCollector is not null)
            {
                Assert.Equal(request.GarbageCollector, runtime.GarbageCollector);
            }
            if (namedCallbacks || providerlessCallbacks)
            {
                Assert.Empty(runtime.InternalApplicationExports);
            }
            var services = new ServiceCollection().AddNetWasmCompiler();
            services.AddSingleton<IBinaryenToolRunner>(provider => new CapturedNativeBinaryenTools(
                tools, suffix, run, provider.GetRequiredService<IExternalToolRunner>()));
            services.AddSingleton<IWasmTools>(provider => new ProcessWasmTools(
                provider.GetRequiredService<IExternalToolRunner>(), new ExternalToolCommand(
                    Path.Combine(tools, "node" + suffix),
                    ["--disable-warning=ExperimentalWarning",
                        Path.Combine(toolchain, "tools", "wasm-tools", "run-wasm-tools.mjs"),
                        Path.Combine(toolchain, "tools", "wasm-tools", "wasm-tools.wasm")])));
            using var provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true,
            });
            var componentTarget = wasmTarget == WasmTarget.Wasm64
                ? ComponentTarget.Wasm64Wasi02 : ComponentTarget.Wasm32Wasi02;
            var linker = provider.GetRequiredService<IRawModuleLinker>();
            var internalExportsPath = Path.Combine(run, "internal-exports.json");
            var sanitized = Path.Combine(run, "sanitized.wasm");
            var final = Path.Combine(run, "final.wasm");
            var internalRuntimeExports = runtime.InternalRuntimeExports
                .Select(export => new WasmInternalExport(export.Name, export.Kind)).ToImmutableArray();
            var internalApplicationExports = runtime.InternalApplicationExports
                .Select(export => new WasmInternalExport(export.Name, export.Kind)).ToImmutableArray();
            File.WriteAllText(internalExportsPath, JsonSerializer.Serialize(
                internalRuntimeExports.AddRange(internalApplicationExports)));
            linker.Link(new(application, runtime.OutputPath, sanitized, componentTarget, FinalWasmOptimization.None)
            {
                InternalRuntimeExports = internalRuntimeExports,
                InternalApplicationExports = internalApplicationExports,
            });
            linker.Link(new(application, runtime.OutputPath, final, componentTarget, FinalWasmOptimization.Oz)
            {
                InternalRuntimeExports = internalRuntimeExports,
                InternalApplicationExports = internalApplicationExports,
            });
            var wit = Path.Combine(run, "application.wit");
            File.WriteAllText(wit, "package integration:native; world application {}\n");
            var inspector = Path.Combine(assets.Root, "src", "NetWasm.Compiler.ComponentModel", "Raw", "JavaScript",
                "run-raw-module-inspection.mjs");
            var decoder = Path.Combine(toolchain, "tools", "binaryen", "index.js");
            foreach (var module in new[] { sanitized, final })
            {
                var binding = provider.GetRequiredService<IRawBuildImportSourceValidator>().Validate(new(
                    new(compilation.FunctionImports, compilation.InteropManifest), wit, "application", wasmTarget,
                    new(Path.Combine(tools, "node" + suffix), inspector, runtime.OutputPath, decoder),
                    new(Path.Combine(tools, "node" + suffix), inspector, module, decoder))
                { RuntimeWitPath = runtimeWit, RuntimeWorld = "runtime-platform" });
                Assert.Equal(binding.ExpectedImports.Length, binding.ObservedImports.Length);
                File.WriteAllText(module + ".bindings.json", JsonSerializer.Serialize(new
                {
                    binding.ExpectedImports,
                    binding.ObservedImports,
                }, JsonOptions));
                var observation = module + ".observations.json";
                commands.Invoke(new(Path.Combine(tools, "node" + suffix),
                    [Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "native-mule-runner.mjs"),
                        assets.Root, target, manifestPath, module, observation, internalExportsPath,
                        nativeRuntime ? "native-runtime" :
                        lastErrors ? "last-errors" :
                        nativeDelegates ? "native-delegates" :
                        convertedMarshalling ? "converted-marshalling" :
                        unmanagedCalls ? "unmanaged-calls" :
                        variadic ? "variadic" :
                        callbackFailure ? "callback-failure" :
                            callbackOnly ? "callback-only" :
                            namedCallbacks ? "named-callbacks" : callbacks ? "callbacks" : "ordinary"],
                    module + ".execution.log"));
                using var observed = JsonDocument.Parse(File.ReadAllText(observation));
                Assert.Equal(0, observed.RootElement.GetProperty("preview1Imports").GetInt32());
                Assert.Equal(0, observed.RootElement.GetProperty("nativeHostFallbacks").GetInt32());
                var observations = observed.RootElement
                    .GetProperty("observations")
                    .EnumerateArray()
                    .Select(instance => instance
                        .EnumerateArray()
                        .Select(value => value.GetInt32())
                        .ToArray())
                    .ToArray();
                if (callbackFailure)
                {
                    Assert.Equal([0], observations[0]);
                    Assert.Equal([102], observations[1]);
                    Assert.Equal(2, observed.RootElement.GetProperty("fatalReports").GetInt32());
                }
                else
                {
                    Assert.All(observations, instance =>
                        Assert.Equal(
                            callbackOnly
                                ? ExpectedCallbackOnlyInvocationValues
                                : namedCallbacks
                                    ? ExpectedNamedCallbackInvocationValues
                                    : ExpectedInvocationValues,
                            instance));
                }
                if (namedCallbacks || providerlessCallbacks)
                {
                    Assert.Contains(
                        callbackFailure
                            ? "native_mule_callback_failure"
                            : callbackOnly
                                ? "native_mule_callback_only"
                                : "native_mule_managed_entry",
                        WasmModuleInspection.ReadExportNames(File.ReadAllBytes(module)));
                }
            }
            Assert.True(new FileInfo(final).Length < 3 * 1024 * 1024);
            File.WriteAllText(Path.Combine(run, "receipt.json"), JsonSerializer.Serialize(new
            {
                target,
                lto,
                optimizedCil,
                generated,
                aggregates,
                aggregateProfile,
                arraysUtf8,
                safeHandles,
                rawMarshalling,
                callbacks,
                namedCallbacks,
                callbackOnly,
                callbackFailure,
                unmanagedCalls,
                compilation.NativeImports,
                SourceSha256 = new Sha256ArtifactDigestCalculator().Calculate(sourcePath),
                AssemblySha256 = new Sha256ArtifactDigestCalculator().Calculate(assembly),
                CoreLibSha256 = new Sha256ArtifactDigestCalculator().Calculate(coreLib),
                NativeSourceSha256 = nativeSource is null
                    ? null
                    : new Sha256ArtifactDigestCalculator().Calculate(nativeSource),
                RuntimeManifestSha256 = new Sha256ArtifactDigestCalculator().Calculate(Path.Combine(runtimeAssets, "runtime-pack.json")),
                CompilerAssemblyHashes = Directory.GetFiles(inputDirectory, "NetWasm.*.dll")
                    .Order(StringComparer.Ordinal).ToDictionary(path => Path.GetFileName(path),
                        path => new Sha256ArtifactDigestCalculator().Calculate(path)),
                ToolHashes = ToolNames.ToDictionary(
                    name => name, name => new Sha256ArtifactDigestCalculator().Calculate(Path.Combine(tools, name + suffix))),
                ArchiveSha256 = providerlessCallbacks
                    ? null
                    : new RuntimeNativeArchiveReader().Read(archive),
                Runtime = runtime,
                SanitizedSha256 = new Sha256ArtifactDigestCalculator().Calculate(sanitized),
                FinalSha256 = new Sha256ArtifactDigestCalculator().Calculate(final),
                InputHashes = Directory.GetFiles(inputDirectory, "*", SearchOption.AllDirectories)
                    .Order(StringComparer.Ordinal).ToDictionary(path => Path.GetRelativePath(inputDirectory, path),
                        path => new Sha256ArtifactDigestCalculator().Calculate(path)),
                BindingHashes = new[] { sanitized, final }.ToDictionary(path => Path.GetFileName(path),
                    path => new Sha256ArtifactDigestCalculator().Calculate(path + ".bindings.json")),
                ProductionRawLinker = true,
                IndependentRuntimeWitValidated = true,
            }, JsonOptions));
        }
    }

    // A fixture with raw DllImports that need it keeps runtime marshalling, which the others disable; only one with
    // LibraryImports has generated sources.
    private static string CompileAndExecuteDesktopOracle(string repository, string run, string source,
        string nativeSource, bool optimizedCil, CommandInvoker commands, bool runtimeMarshalling = false,
        bool generatesSources = true)
    {
        // Maintainer composition only. Ordinary SDK consumers never need a native compiler.
        var projectDirectory = Path.Combine(run, "desktop-generator");
        Directory.CreateDirectory(projectDirectory);
        var project = Path.Combine(projectDirectory, "NativeGenerator.csproj");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "NativeGenerator.csproj.txt"), project);
        File.Copy(Path.Combine(repository, "global.json"), Path.Combine(projectDirectory, "global.json"));
        File.Copy(source, Path.Combine(projectDirectory, "NativeMule.cs"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "IntegrationAssets", "NativeDesktopMain.cs.txt"),
            Path.Combine(projectDirectory, "Program.cs"));
        var configuration = optimizedCil ? "Release" : "Debug";
        commands.Invoke(new("dotnet", ["build", project, "-c", configuration,
            "-p:CompilerGeneratedFilesOutputPath=" + Path.Combine(projectDirectory, "obj", "generated"),
            "-p:DisableRuntimeMarshalling=" + (runtimeMarshalling ? "false" : "true")],
            Path.Combine(run, "desktop-build.log")));
        var output = Path.Combine(projectDirectory, "bin", configuration, "net10.0");
        var library = Path.Combine(output, "libmule" + (OperatingSystem.IsMacOS() ? ".dylib" : ".so"));
        commands.Invoke(new("clang", [OperatingSystem.IsMacOS() ? "-dynamiclib" : "-shared", "-fPIC", "-O2",
            nativeSource, "-o", library], Path.Combine(run, "desktop-native.log")));
        var assembly = Path.Combine(output, "NativeGenerator.dll");
        commands.Invoke(new("dotnet", [assembly], Path.Combine(run, "desktop-execution.log")));
        var generatedDirectory = Path.Combine(projectDirectory, "obj", "generated");
        var generatedSources = Directory.Exists(generatedDirectory)
            ? Directory.GetFiles(generatedDirectory, "*.cs", SearchOption.AllDirectories)
            : [];
        Assert.Equal(generatesSources, generatedSources.Length != 0);
        File.WriteAllText(Path.Combine(run, "desktop-receipt.json"), JsonSerializer.Serialize(new
        {
            AssemblySha256 = new Sha256ArtifactDigestCalculator().Calculate(assembly),
            NativeSha256 = new Sha256ArtifactDigestCalculator().Calculate(library),
            GeneratedSourceHashes = generatedSources.Order(StringComparer.Ordinal).ToDictionary(
                path => Path.GetRelativePath(projectDirectory, path), path => new Sha256ArtifactDigestCalculator().Calculate(path)),
            DesktopOraclePassed = true,
        }, JsonOptions));
        return assembly;
    }

    private static string RequiredDirectory(string name)
    {
        var path = Environment.GetEnvironmentVariable(name);
        Assert.False(string.IsNullOrWhiteSpace(path));
        Assert.True(Directory.Exists(path));
        return path!;
    }

    private sealed class CapturedNativeBinaryenTools(
        string directory, string suffix, string logs, IExternalToolRunner processes) : IBinaryenToolRunner
    {
        private int _invocations;

        public ToolResult Run(string toolId, ImmutableArray<string> arguments)
        {
            Assert.Contains(toolId, BinaryenToolIds.Required);
            var result = processes.Run(Path.Combine(directory, toolId + suffix), arguments);
            var log = Path.Combine(logs, "production-" + toolId + "-" + ++_invocations);
            File.WriteAllText(log + ".stdout.log", result.StandardOutput);
            File.WriteAllText(log + ".stderr.log", result.StandardError);
            return result;
        }
    }
}
