// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Units;

// Kept compiled units never stand in for a changed input: a compile whose implementation,
// reference view (facade) or assembly alias changed, or whose package provenance changed,
// fails exactly as a compile without units does, and never reports the old provenance. Both
// compile without optimization, as the frontend cache's parity tests did; the kept and cold
// compiles report a broken library callee alike, from the callee.
public sealed class CompiledUnitInputChangeTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, "implementation")]
    [InlineData(WasmTarget.Wasm64, "implementation")]
    [InlineData(WasmTarget.Wasm32, "facade")]
    [InlineData(WasmTarget.Wasm64, "facade")]
    [InlineData(WasmTarget.Wasm32, "alias")]
    [InlineData(WasmTarget.Wasm64, "alias")]
    public void ChangedSemanticInputsCannotRestorePreviouslyValidLibraryCode(WasmTarget target, string change)
    {
        using var assets = TestAssets.Create();
        var contract = assets.CompileSource("Mutable.Contract", """
            namespace Shared;
            public static class Api { public static int Read() => 42; }
            """);
        var provider = assets.CompileSource("Mutable.Provider", """
            namespace Shared;
            public static class Api { public static int Read() => 42; }
            """);
        var missing = assets.CompileSource("Missing.Provider", """
            namespace Shared;
            public static class Api { public static int Read() => 43; }
            """);
        var library = assets.CompileSource("Mutable.Library", change == "implementation" ? """
            namespace Library;
            public static class Bridge { public static int Read() => 42; }
            """ : """
            namespace Library;
            public static class Bridge { public static int Read() => Shared.Api.Read(); }
            """, contract);
        var app = assets.CompileSource("Mutable.Application", """
            namespace Application;
            public static class Entry { public static int Run(int input) => Library.Bridge.Read(); }
            """, library);
        if (change == "facade")
            assets.CompileSource("Mutable.Contract", """
                [assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(Shared.Api))]
                """, provider);
        var options = new CompilerOptions(app,
            change == "implementation" ? [assets.CoreLib, library] : [assets.CoreLib, library, provider],
            "Application.Entry", "Run", [], target, Optimization: FinalWasmOptimization.None,
            MetadataReferencePaths: change == "facade" ? [contract] : [],
            ReferenceAssemblyAliases: change == "alias"
                ? ImmutableDictionary<string, string>.Empty.Add("Mutable.Contract", "Mutable.Provider") : null)
        {
            IntermediateOutputPath = Path.Combine(assets.Directory, "obj"),
            CompiledUnits = true,
        };
        Assert.NotEmpty(NetWasmCompiler.Compile(options).ApplicationModule);

        if (change == "implementation")
            assets.CompileSource("Mutable.Library", """
                namespace Library;
                public static class Bridge { public static int Read() => Shared.Api.Read(); }
                """, missing);
        else if (change == "facade")
            assets.CompileSource("Mutable.Contract", """
                [assembly: System.Runtime.CompilerServices.TypeForwardedTo(typeof(Shared.Api))]
                """, missing);
        else
            options = options with
            {
                ReferenceAssemblyAliases = ImmutableDictionary<string, string>.Empty.Add("Mutable.Contract", "Missing.Provider"),
            };

        var kept = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options));
        var cold = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options with
        {
            IntermediateOutputPath = null,
            CompiledUnits = false,
        }));
        Assert.Equal(DiagnosticCode.AssemblyResolution, kept.Diagnostic.Code);
        Assert.Equal(cold.Diagnostic.Code, kept.Diagnostic.Code);
        Assert.Equal(cold.Diagnostic.Message, kept.Diagnostic.Message);
        Assert.Equal(cold.Diagnostic.Context, kept.Diagnostic.Context);
        Assert.True(cold.Diagnostic.DependencyChain.SequenceEqual(kept.Diagnostic.DependencyChain));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void KeptUnitsDoNotBypassRejectionOrReuseOldPackageProvenance(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var dependency = assets.CompileSource("Cache.Dependency", """
            namespace Dependency;
            public static class Api { public static int Read() => 42; }
            """);
        var library = assets.CompileSource("Cache.Library", """
            namespace Library;
            public static class Api
            {
                public static int Safe(int input) => input + 1;
                public static int Broken() => Dependency.Api.Read();
            }
            """, dependency);
        var app = assets.CompileSource("Cache.Application", Application(false), library, dependency);
        var options = new CompilerOptions(app, [assets.CoreLib, library],
            "Application.Entry", "Run", [], target, Optimization: FinalWasmOptimization.None)
        {
            IntermediateOutputPath = Path.Combine(assets.Directory, "obj"),
            CompiledUnits = true,
            ReferenceOrigins = [new(library, CompilationReferenceRole.Implementation,
                "Previous.Package", "1.0.0", "lib/netstandard2.1/Cache.Library.dll")],
        };
        Assert.NotEmpty(NetWasmCompiler.Compile(options).ApplicationModule);

        assets.CompileSource("Cache.Application", Application(true), library, dependency);
        options = options with
        {
            ReferenceOrigins = [options.ReferenceOrigins[0] with { PackageId = "Current.Package", PackageVersion = "2.0.0" }],
        };
        var kept = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options));
        var cold = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options with
        {
            IntermediateOutputPath = null,
            CompiledUnits = false,
        }));
        Assert.Equal(DiagnosticCode.AssemblyResolution, kept.Diagnostic.Code);
        Assert.Equal(cold.Diagnostic.Code, kept.Diagnostic.Code);
        Assert.Equal(cold.Diagnostic.Message, kept.Diagnostic.Message);
        Assert.Equal(cold.Diagnostic.Context, kept.Diagnostic.Context);
        Assert.Equal(cold.Diagnostic.Origin, kept.Diagnostic.Origin);
        Assert.True(cold.Diagnostic.DependencyChain.SequenceEqual(kept.Diagnostic.DependencyChain));
        Assert.DoesNotContain("Previous.Package", kept.Message, StringComparison.Ordinal);
        Assert.NotEmpty(kept.Diagnostic.DependencyChain);
    }

    // A message folds to the text in its library's embedded table, so a caller's code depends on that table: rebuilding the
    // library with one text changed, to another of the same length, gives the callers the new text.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void AChangedMessageReachesTheCodeThatFoldsIt(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var options = HashingItsText(assets, MessageLibrary(assets, "The first text."), target, optimization) with
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", false),
        };
        // Folded, the lookup is not in the program, so its callers hold the text.
        Assert.DoesNotContain(NetWasmCompiler.Compile(options).Program.Methods.Values, body => body.Method.Definition.Name == "GetResourceString");
        // As nwc compiles: at O0 the last compile's module is served where nothing changed.
        Assert.Equal((Hash("The first text."), optimization == FinalWasmOptimization.O0), Execute(options, assets));

        MessageLibrary(assets, "The other text.");

        Assert.Equal((Hash("The other text."), false), Execute(options, assets));
    }

    // The name of a type known when the program is built is text in the code that reads it, so that code depends on the
    // name: renaming the type, to a name of the same length, changes nothing else in the method.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ARenamedTypeReachesTheCodeThatHoldsItsName(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var options = HashingItsText(assets, NameLibrary("First"), target, FinalWasmOptimization.Oz) with { EmitTypeNames = true };
        Assert.Equal(Hash("First"), Execute(options, assets).Result);

        NameLibrary("Other");

        Assert.Equal((Hash("Other"), false), Execute(options, assets));

        string NameLibrary(string name) => assets.CompileSource("Name.Library", $$"""
            namespace Library;
            public static class Api { public static string Text() => typeof({{name}}).Name; }
            internal static class {{name}};
            """);
    }

    private static CompilerOptions HashingItsText(TestAssets assets, string library, WasmTarget target, FinalWasmOptimization optimization)
    {
        var app = assets.CompileSource("Text.Application", """
            namespace Application;
            public static class Entry
            {
                public static int Run(int input)
                {
                    foreach (var character in Library.Api.Text()) input = input * 31 + character;
                    return input;
                }
            }
            """, library);
        return new(app, [.. TestAssets.WithFrameworkReferences(app, [assets.CoreLib, library])], "Application.Entry", "Run", [], target,
            Optimization: optimization)
        {
            IntermediateOutputPath = Path.Combine(assets.Directory, "obj"),
            CompiledUnits = true,
        };
    }

    private static int Hash(string text) => text.Aggregate(41, (hash, character) => unchecked(hash * 31 + character));

    private static (int Result, bool Served) Execute(CompilerOptions options, TestAssets assets)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var result = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
        return (CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 41, options.Target,
            result.StaticDataEnd), result.PatchedLastCompile);
    }

    // Its message lookup as .NET compiles its own libraries' in a release build, with the substitution that lets a project's
    // switch decide it.
    private static string MessageLibrary(TestAssets assets, string text)
    {
        var table = Path.Combine(assets.Directory, "SR.resources");
        using (var writer = new System.Resources.ResourceWriter(table))
        {
            writer.AddResource("Message", text);
        }
        var substitutions = Path.Combine(assets.Directory, "ILLink.Substitutions.xml");
        File.WriteAllText(substitutions, """
            <linker>
              <assembly fullname="Message.Library" feature="System.Resources.UseSystemResourceKeys" featurevalue="false">
                <type fullname="System.SR">
                  <method signature="System.Boolean UsingResourceKeys()" body="stub" value="false" />
                </type>
              </assembly>
            </linker>
            """);
        return assets.CompileSourceWithResources("Message.Library", """
            using System;
            using System.Resources;
            namespace FxResources.Message.Library { internal static class SR { } }
            namespace System
            {
                internal static class SR
                {
                    private static readonly bool s_usingResourceKeys = AppContext.TryGetSwitch("Example.Keys", out var keys) && keys;
                    internal static bool UsingResourceKeys() => s_usingResourceKeys;
                    private static ResourceManager? s_resourceManager;
                    internal static ResourceManager ResourceManager =>
                        s_resourceManager ?? (s_resourceManager = new ResourceManager(typeof(FxResources.Message.Library.SR)));
                    private static string GetResourceString(string resourceKey)
                    {
                        if (UsingResourceKeys())
                        {
                            return resourceKey;
                        }
                        string? resourceString = null;
                        try
                        {
                            resourceString = ResourceManager.GetString(resourceKey);
                        }
                        catch (MissingManifestResourceException) { }
                        return resourceString!;
                    }
                    internal static string Message => GetResourceString("Message");
                }
            }
            namespace Library
            {
                public static class Api { public static string Text() => System.SR.Message; }
            }
            """, [(substitutions, "ILLink.Substitutions.xml"), (table, "FxResources.Message.Library.SR.resources")], optimize: true);
    }

    private static string Application(bool broken) => $$"""
        namespace Application;
        public static class Entry
        {
            public static int Run(int input) => {{(broken ? "Safe(input) + Broken()" : "Safe(input)")}};
            private static int Safe(int input) => Library.Api.Safe(input);
            private static int Broken() => Library.Api.Broken();
        }
        """;
}
