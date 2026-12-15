// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// An attribute query on an assembly known only at run time, with one sealed attribute type as its filter, answers from
// the program's assemblies that carry the attribute: a library reading its own version from an Assembly it is handed, as
// OpenAI's, System.ClientModel's and Azure.Core's user-agent policies do with
// GetCustomAttribute<AssemblyInformationalVersionAttribute>(). Every query form answers (the generic extensions,
// Attribute's statics, Assembly's own methods); an assembly without the attribute answers false, null or an empty array;
// a null target throws as on .NET; and the target is told apart however the program reached its Assembly: through a
// type it has at run time, as the entry assembly, or by name.
public sealed class RuntimeAssemblyAttributeQueryCompilationTests
{
    private const string Library = """
        using System;
        using System.Reflection;
        using System.Runtime.CompilerServices;

        [assembly: AssemblyInformationalVersion("2.15.0+library")]
        [assembly: AssemblyMetadata("Channel", "stable")]

        namespace VersionedLibrary;

        // The user-agent pattern: the caller hands over the assembly whose version goes into the header.
        public sealed class Telemetry(Assembly assembly)
        {
            public string UserAgent =>
                "library/" + (assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?");
        }

        public sealed class Client
        {
            public Telemetry Telemetry { get; } = new(typeof(Client).Assembly);
        }
        """;

    private const string Bare = """
        namespace BareLibrary;

        public sealed class Thing
        {
            public int Value => 1;
        }
        """;

    // Only a static method of it is reached: the program has no type of it at run time. The program lists an assembly
    // whose code it has, so the method stays a call at every level.
    private const string Loaded = """
        using System.Reflection;
        using System.Runtime.CompilerServices;

        [assembly: AssemblyInformationalVersion("3.0.0+loaded")]

        namespace LoadedLibrary;

        public static class Statics
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Two() => 2;
        }
        """;

    private const string Application = """
        using System;
        using System.Linq;
        using System.Reflection;
        using System.Runtime.CompilerServices;

        [assembly: AssemblyInformationalVersion("1.0.0+app")]

        namespace AssemblyQueries;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Assembly Pick(int index) => index switch
            {
                0 => typeof(VersionedLibrary.Client).Assembly,
                1 => typeof(BareLibrary.Thing).Assembly,
                2 => Assembly.GetEntryAssembly()!,
                _ => Assembly.Load("LoadedLibrary"),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string? Version(Assembly assembly) =>
                assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Defined(Assembly assembly) =>
                Attribute.IsDefined(assembly, typeof(AssemblyInformationalVersionAttribute));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object? Single(Assembly assembly) =>
                Attribute.GetCustomAttribute(assembly, typeof(AssemblyMetadataAttribute), false);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Own(Assembly assembly, bool inherit) =>
                assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), inherit).Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool OwnDefined(Assembly assembly) =>
                assembly.IsDefined(typeof(AssemblyInformationalVersionAttribute), false);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Many(Assembly assembly) =>
                assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Count();

            public static int Run(int input)
            {
                if (new VersionedLibrary.Client().Telemetry.UserAgent != "library/2.15.0+library") return 1;
                if (Version(Pick(0)) != "2.15.0+library" || Version(Pick(1)) is not null) return 2;
                if (Version(Pick(2)) != "1.0.0+app" || LoadedLibrary.Statics.Two() != 2 || Version(Pick(3)) != "3.0.0+loaded") return 3;
                if (!Defined(Pick(0)) || Defined(Pick(1)) || !OwnDefined(Pick(2)) || OwnDefined(Pick(1))) return 4;
                if (Single(Pick(0)) is not AssemblyMetadataAttribute { Key: "Channel", Value: "stable" } || Single(Pick(2)) is not null) return 5;
                if (Own(Pick(0), input > 0) != 1 || Own(Pick(1), true) != 0 || Many(Pick(0)) != 1 || Many(Pick(3)) != 0) return 6;
                try { Version(input > 100 ? Pick(0) : null!); return 7; }
                catch (ArgumentNullException exception) when (exception.ParamName == "element") { }
                try { Own(input > 100 ? Pick(0) : null!, true); return 8; }
                catch (NullReferenceException) { }
                return input + 1;
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, false, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, false, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, true, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, true, FinalWasmOptimization.O3)]
    public void ARunTimeAssemblysAttributesAreRead(WasmTarget target, bool optimizedIl, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileSource("VersionedLibrary", Library);
        var bare = assets.CompileSource("BareLibrary", Bare);
        var loaded = assets.CompileSource("LoadedLibrary", Loaded);
        var name = $"AssemblyQueries{target}{(optimizedIl ? "Release" : "")}{optimization}";
        var application = optimizedIl
            ? assets.CompileOptimizedSource(name, Application.Replace("AssemblyQueries", name, StringComparison.Ordinal), library, bare, loaded)
            : assets.CompileSource(name, Application.Replace("AssemblyQueries", name, StringComparison.Ordinal), library, bare, loaded);
        var result = NetWasmCompiler.Compile(new(application, [assets.CoreLib, library, bare, loaded], $"{name}.EntryPoint", "Run",
            [new("run", $"{name}.EntryPoint", "Run")], Target: target, Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Equal(42, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }
}
