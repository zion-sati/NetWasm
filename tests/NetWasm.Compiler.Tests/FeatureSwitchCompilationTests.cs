// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A project's Trim="true" feature switch folds its [FeatureSwitchDefinition] getter to the project's value, as ILLink
// substitutes it, so the code the switch guards leaves the program; without the option the getter runs.
public sealed class FeatureSwitchCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void AFoldedSwitchRemovesTheCodeItGuards(bool enabled, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("FeatureSwitchFixture", Source);

        var result = NetWasmCompiler.Compile(Options(assets, assembly, target) with
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add(Switch, enabled),
        });

        Assert.Equal(enabled, Reaches(result, "Expensive"));
        Assert.Equal(enabled ? 124 : 42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 41, target, result.StaticDataEnd));
    }

    [Fact]
    public void WithoutTheOptionTheGetterRuns()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("FeatureSwitchFixture", Source);

        var result = NetWasmCompiler.Compile(Options(assets, assembly, WasmTarget.Wasm32));

        Assert.True(Reaches(result, "Expensive"));
        Assert.Equal(124, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 41, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // AppContext reads the project's RuntimeHostConfigurationOption items as .NET reads runtimeconfig.json's properties;
    // an app's own SetData and SetSwitch still come first, and an unset name has no value.
    [Fact]
    public void AppContextReadsTheProjectsRuntimeProperties()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("RuntimePropertiesFixture", """
            using System;
            namespace RuntimePropertiesFixture;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    if (AppContext.GetData("Example.Text") as string != "a=b c") return 1;
                    if (!AppContext.TryGetSwitch("Example.Flag", out var flag) || !flag) return 2;
                    if (!AppContext.TryGetSwitch("Example.Off", out var off) || off) return 3;
                    if (AppContext.GetData("Example.Missing") is not null) return 4;
                    if (AppContext.TryGetSwitch("System.Resources.UseSystemResourceKeys", out _)) return 5;
                    AppContext.SetData("Example.Text", "set");
                    if (AppContext.GetData("Example.Text") as string != "set") return 6;
                    AppContext.SetSwitch("Example.Flag", false);
                    if (!AppContext.TryGetSwitch("Example.Flag", out flag) || flag) return 7;
                    return input + 1;
                }
            }
            """);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib],
            "RuntimePropertiesFixture.EntryPoint", "Run", []) with
        {
            RuntimeProperties = [("Example.Flag", "true"), ("Example.Off", "False"), ("Example.Text", "a=b c")],
        });

        Assert.Equal(42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 41, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // A package's ILLink.Substitutions.xml stubs a method under a feature switch's value, as Microsoft.Extensions
    // packages stub System.SR.UsingResourceKeys() for System.Resources.UseSystemResourceKeys: the project's folded
    // switch selects the stub, and the resource path leaves the program.
    [Theory]
    [InlineData(true, 42)]
    [InlineData(false, 124)]
    public void APackagesSubstitutionStubsTheMethodTheSwitchSelects(bool usingKeys, int expected)
    {
        using var assets = TestAssets.Create();
        var substitutions = Path.Combine(assets.Directory, "ILLink.Substitutions.xml");
        File.WriteAllText(substitutions, """
            <linker>
              <assembly fullname="SubstitutionFixture" feature="System.Resources.UseSystemResourceKeys" featurevalue="true">
                <type fullname="System.SR">
                  <method signature="System.Boolean UsingResourceKeys()" body="stub" value="true" />
                  <method signature="System.String Unsupported()" body="stub" value="x" />
                </type>
              </assembly>
            </linker>
            """);
        var assembly = assets.CompileSourceWithResources("SubstitutionFixture", """
            using System;
            using System.Runtime.CompilerServices;
            namespace System
            {
                internal static class SR
                {
                    [MethodImpl(MethodImplOptions.NoInlining)]
                    internal static bool UsingResourceKeys() => AppContext.TryGetSwitch("Example.Keys", out var keys) && keys;
                }
            }
            namespace SubstitutionFixture
            {
                public static class Resources
                {
                    [MethodImpl(MethodImplOptions.NoInlining)]
                    public static int Lookup(int input) => input * 3 + 1;
                }

                public static class EntryPoint
                {
                    public static int Run(int input) => System.SR.UsingResourceKeys() ? input + 1 : Resources.Lookup(input);
                }
            }
            """, [(substitutions, "ILLink.Substitutions.xml")]);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib],
            "SubstitutionFixture.EntryPoint", "Run", []) with
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", usingKeys),
        });

        Assert.Equal(!usingKeys, Reaches(result, "Lookup"));
        Assert.Equal(expected, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 41, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    // A library compiled as .NET compiles its own passes each key to a lookup that gives the key back under the switch, and
    // otherwise reads the library's embedded string table. Either way its messages fold as ones SR holds itself do: the
    // program carries only the string it reads, formats it without string.Join or string.Format, and leaves the table and
    // the resource reader out. A key the table lacks is still looked up.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void MessagesThroughDotNetsResourceLookupFold(bool usingKeys, bool readsMissing)
    {
        using var assets = TestAssets.Create();
        var substitutions = Path.Combine(assets.Directory, "ILLink.Substitutions.xml");
        File.WriteAllText(substitutions, """
            <linker>
              <assembly fullname="ResourceLookupFixture" feature="System.Resources.UseSystemResourceKeys" featurevalue="true">
                <type fullname="System.SR">
                  <method signature="System.Boolean UsingResourceKeys()" body="stub" value="true" />
                </type>
              </assembly>
              <assembly fullname="ResourceLookupFixture" feature="System.Resources.UseSystemResourceKeys" featurevalue="false">
                <type fullname="System.SR">
                  <method signature="System.Boolean UsingResourceKeys()" body="stub" value="false" />
                </type>
              </assembly>
            </linker>
            """);
        var table = Path.Combine(assets.Directory, "SR.resources");
        using (var writer = new System.Resources.ResourceWriter(table))
        {
            writer.AddResource("Argument_TooLarge", "The value {0} is too large.");
            writer.AddResource("Argument_Unread", "No program reads this.");
        }
        var assembly = assets.CompileSourceWithResources("ResourceLookupFixture", """
            using System;
            using System.Resources;
            namespace FxResources.ResourceLookupFixture
            {
                internal static class SR { }
            }
            namespace System
            {
                internal static class SR
                {
                    private static readonly bool s_usingResourceKeys = AppContext.TryGetSwitch("Example.Keys", out var keys) && keys;
                    internal static bool UsingResourceKeys() => s_usingResourceKeys;
                    private static ResourceManager? s_resourceManager;
                    internal static ResourceManager ResourceManager =>
                        s_resourceManager ?? (s_resourceManager = new ResourceManager(typeof(FxResources.ResourceLookupFixture.SR)));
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
                    internal static string Argument_TooLarge => GetResourceString("Argument_TooLarge");
                    internal static string Argument_Missing => GetResourceString("Argument_Missing");
                    internal static string Format(string resourceFormat, object? p1)
                    {
                        if (UsingResourceKeys())
                        {
                            return string.Join(", ", resourceFormat, p1);
                        }
                        return string.Format(resourceFormat, p1);
                    }
                }
            }
            namespace ResourceLookupFixture
            {
                public static class EntryPoint
                {
                    // "Argument_TooLarge, 41", or "The value 41 is too large."
                    public static int Message(int input)
                    {
                        var message = System.SR.Format(System.SR.Argument_TooLarge, input);
                        return message.Length == 21 && message[0] == 'A' && message[20] == '1' ||
                            message.Length == 26 && message[10] == '4' && message[25] == '.' ? 42 : message.Length;
                    }

                    public static int Missing(int input) => System.SR.Argument_Missing is null ? 42 : input;
                }
            }
            """, [(substitutions, "ILLink.Substitutions.xml"), (table, "FxResources.ResourceLookupFixture.SR.resources")], optimize: true);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib],
            "ResourceLookupFixture.EntryPoint", readsMissing ? "Missing" : "Message", []) with
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", usingKeys),
        });

        Assert.Equal(42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 41, WasmTarget.Wasm32, result.StaticDataEnd));
        Assert.Equal(readsMissing, Reaches(result, "GetResourceString"));
        Assert.Equal(readsMissing, Reaches(result, "get_ResourceManager"));
        Assert.Equal(readsMissing, result.ApplicationModule.AsSpan().IndexOf("No program reads this."u8) >= 0);
        if (!readsMissing)
        {
            Assert.False(Reaches(result, "Join"));
            Assert.DoesNotContain(result.Program.Methods.Values, body =>
                body.Method.Definition.Name == "Format" && body.Method.DeclaringType.CanonicalName == "primitive:string");
        }
    }

    // CoreLib's messages answer with their resource keys under System.Resources.UseSystemResourceKeys, as upstream's SR
    // does, SR.Format writing the key and its arguments; the switch folds, and a project that leaves it unset gets its
    // default, false, so the program carries only the strings it reads and no run-time lookup of the switch.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void CoreLibMessagesFollowTheResourceKeysSwitch(bool? usingKeys)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ResourceKeysFixture", """
            using System;
            namespace ResourceKeysFixture;

            public static class EntryPoint
            {
                public static string? Missing;

                public static int Run(int input)
                {
                    var keys = input == 0;
                    try
                    {
                        _ = Missing!.Length;
                        return 1;
                    }
                    catch (NullReferenceException e)
                    {
                        // The key, Arg_NullReferenceException, or the text, Object reference not set to an instance of
                        // an object., told apart by length and first letter so the program holds neither string.
                        if (e.Message.Length != (keys ? 26 : 53) || e.Message[0] != (keys ? 'A' : 'O'))
                            return 2;
                    }
                    // ArgumentNull_Generic Arg_ParamName_Name, p or Value cannot be null. (Parameter 'p')
                    var argument = new ArgumentNullException("p").Message;
                    if (argument.Length != (keys ? 42 : 37) || argument[0] != (keys ? 'A' : 'V') || argument[^1] != (keys ? 'p' : ')'))
                        return 3;
                    return 42;
                }
            }
            """);
        var options = new CompilerOptions(assembly, [assets.CoreLib], "ResourceKeysFixture.EntryPoint", "Run", []);
        if (usingKeys is { } value)
            options = options with { FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", value) };

        var result = NetWasmCompiler.Compile(options);

        var keys = usingKeys == true;
        Assert.Equal(42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, keys ? 0 : 1, WasmTarget.Wasm32, result.StaticDataEnd));
        Assert.Equal(keys, Contains(result, "Arg_NullReferenceException"));
        Assert.Equal(!keys, Contains(result, "Object reference not set to an instance of an object."));
        Assert.False(Reaches(result, "GetUsingResourceKeysSwitchValue"));
    }

    // The libraries' messages follow the switch as CoreLib's do: each library embeds the substitutions upstream generates
    // for its SR classes, System.SR or one in the library's own namespace, so the switch folds there too, and the program
    // carries only the string it reads.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void LibraryMessagesFollowTheResourceKeysSwitch(bool? usingKeys)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("LibraryResourceKeysFixture", """
            using System;
            using System.Linq;
            namespace LibraryResourceKeysFixture;

            public static class EntryPoint
            {
                public static int Run(int input)
                {
                    var keys = input == 0;
                    try
                    {
                        _ = Array.Empty<int>().First();
                        return 1;
                    }
                    catch (InvalidOperationException e)
                    {
                        // System.Linq's key, NoElements, or its text, Sequence contains no elements, told apart by
                        // length and first letter so the program holds neither string.
                        if (e.Message.Length != (keys ? 10 : 29) || e.Message[0] != (keys ? 'N' : 'S'))
                            return 2;
                    }
                    // System.Transactions.SR, outside namespace System: TransactionAborted or The transaction has aborted.
                    var aborted = new System.Transactions.TransactionAbortedException().Message;
                    if (aborted.Length != (keys ? 18 : 28) || aborted[1] != (keys ? 'r' : 'h'))
                        return 3;
                    // System.ComponentModel.Primitives: InvalidEnumArgument, , 42, DayOfWeek or The value of argument ''
                    // (42) is invalid for Enum type 'DayOfWeek'. (with the enum's name as the compile gives it);
                    // PropertyCategoryWindowStyle or Window Style; and with no message, ArgumentException's own:
                    // Arg_ArgumentException or Value does not fall within the expected range.
                    var invalid = new System.ComponentModel.InvalidEnumArgumentException(null, 42, typeof(DayOfWeek)).Message;
                    if (invalid.Length != (keys ? 27 : 58) + typeof(DayOfWeek).Name.Length || invalid[0] != (keys ? 'I' : 'T'))
                        return 4;
                    var category = System.ComponentModel.CategoryAttribute.WindowStyle.Category;
                    if (category.Length != (keys ? 27 : 12) || category[0] != (keys ? 'P' : 'W'))
                        return 5;
                    var plain = new System.ComponentModel.InvalidEnumArgumentException().Message;
                    if (plain.Length != (keys ? 21 : 46) || plain[0] != (keys ? 'A' : 'V'))
                        return 6;
                    // System.Collections.NonGeneric: InvalidOperation_EmptyQueue or Queue empty.
                    try
                    {
                        _ = new System.Collections.Queue().Dequeue();
                        return 7;
                    }
                    catch (InvalidOperationException e)
                    {
                        if (e.Message.Length != (keys ? 27 : 12) || e.Message[0] != (keys ? 'I' : 'Q'))
                            return 8;
                    }
                    // System.Collections.Specialized: BitVectorFull or Bit vector is full.
                    try
                    {
                        _ = System.Collections.Specialized.BitVector32.CreateMask(int.MinValue);
                        return 9;
                    }
                    catch (InvalidOperationException e)
                    {
                        if (e.Message.Length != (keys ? 13 : 19) || e.Message[3] != (keys ? 'V' : ' '))
                            return 10;
                    }
                    return 42;
                }
            }
            """);
        var options = new CompilerOptions(assembly, [.. TestAssets.WithFrameworkReferences(assembly, [assets.CoreLib])],
            "LibraryResourceKeysFixture.EntryPoint", "Run", []);
        if (usingKeys is { } value)
            options = options with { FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Resources.UseSystemResourceKeys", value) };

        var result = NetWasmCompiler.Compile(options);

        var keys = usingKeys == true;
        Assert.Equal(42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, keys ? 0 : 1, WasmTarget.Wasm32, result.StaticDataEnd));
        Assert.Equal(keys, Contains(result, "NoElements"));
        Assert.Equal(!keys, Contains(result, "Sequence contains no elements"));
        Assert.Equal(keys, Contains(result, "TransactionAborted"));
        Assert.Equal(!keys, Contains(result, "The transaction has aborted."));
        Assert.Equal(keys, Contains(result, "PropertyCategoryWindowStyle"));
        Assert.Equal(!keys, Contains(result, "Window Style"));
        Assert.Equal(!keys, Contains(result, "is invalid for Enum type"));
        Assert.Equal(keys, Contains(result, "InvalidOperation_EmptyQueue"));
        Assert.Equal(!keys, Contains(result, "Queue empty."));
        Assert.Equal(keys, Contains(result, "BitVectorFull"));
        Assert.Equal(!keys, Contains(result, "Bit vector is full."));
        Assert.False(Reaches(result, "GetUsingResourceKeysSwitchValue"));
    }

    private static bool Contains(CompilationResult result, string text) =>
        result.ApplicationModule.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(text)) >= 0;

    private const string Switch = "FeatureSwitchFixture.Feature.IsSupported";

    private static bool Reaches(CompilationResult result, string name) =>
        result.Program.Methods.Values.Any(body => body.Method.Definition.Name == name);

    private static CompilerOptions Options(TestAssets assets, string assembly, WasmTarget target) =>
        new(assembly, [assets.CoreLib], "FeatureSwitchFixture.EntryPoint", "Run", [], Target: target);

    private const string Source = """
        using System;
        using System.Diagnostics.CodeAnalysis;
        using System.Runtime.CompilerServices;
        namespace FeatureSwitchFixture;

        public static class Feature
        {
            [FeatureSwitchDefinition("FeatureSwitchFixture.Feature.IsSupported")]
            public static bool IsSupported =>
                !AppContext.TryGetSwitch("FeatureSwitchFixture.Feature.IsSupported", out var enabled) || enabled;
        }

        public static class Guarded
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Expensive(int input) => input * 3 + 1;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => Feature.IsSupported ? Guarded.Expensive(input) : input + 1;
        }
        """;
}
