// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A program that writes and reads polymorphic values with System.Text.Json formats a type discriminator into an error
// message (ThrowHelper's TypedCompositeFormat<Type, object, ...>), whose object hole calls ISpanFormattable.TryFormat.
// The discriminators are strings and boxed ints, so the hole's receivers are those, and the program does not carry
// the local time zone or the reader of its zoneinfo file, which formatting a DateTime with a format can need. The
// discriminator reaches the hole through Deconstruct's out parameters, which the receiver flow follows into the
// caller's locals.
public sealed class JsonPolymorphismPayForUseCompilationTests
{
    // By canonical name: the local time zone, whose offset a formatted DateTime can need, and through which the
    // zoneinfo file reader is reached. (A boxed DateTime's own ToString() formats invariantly, without it.)
    private static readonly string[] TimeMachinery = ["[NetWasm.CoreLib]System.TimeZoneInfo"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void PolymorphicValuesCarryNoLocalTimeZone(WasmTarget target, FinalWasmOptimization optimization) =>
        CarriesNoLocalTimeZone(Source, "Fixture.EntryPoint", target, optimization);

    // The compatibility corpus also reads values into object, through out parameters (TryGetValue(key, out object)),
    // whose stores the receiver flow follows back into each caller's local; a boxed DateTime sits beside it.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.Oz)]
    public void TheCompatibilityCorpusCarriesNoLocalTimeZone(WasmTarget target, FinalWasmOptimization optimization) =>
        CarriesNoLocalTimeZone(Correctness.JsonPolymorphismCompatibilityCorpusTests.Source + """

            public static class StampedEntryPoint
            {
                private static readonly object s_stamp = DateTime.UnixEpoch;

                public static int Run(int input) => EntryPoint.Run(input) + (s_stamp.GetHashCode() == 12345 ? 1 : 0);
            }
            """, "NetWasm.Correctness.JsonPolymorphism.StampedEntryPoint", target, optimization);

    private static void CarriesNoLocalTimeZone(string source, string entryType, WasmTarget target,
        FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("JsonPolymorphismPayForUseFixture", source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], entryType, "Run",
            [], Target: target, Optimization: optimization,
            ReferenceAssemblyAliases: ImmutableDictionary<string, string>.Empty.Add("System.Private.CoreLib", "NetWasm.CoreLib"),
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0")
        {
            FeatureSwitches = Correctness.JsonPolymorphismCompatibilityCorpusTests.SdkJsonSwitches,
        });
        var reachable = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(body => body.Method.CanonicalName)
            .ToArray();

        // The program does format a discriminator through an object hole (Type and object, as ThrowHelper's
        // duplicate-discriminator message does): the check is not vacuous.
        Assert.Contains(reachable, method => method.Contains("FormattedHole`1<primitive:object>", StringComparison.Ordinal));
        Assert.DoesNotContain(reachable, method => TimeMachinery.Any(type => method.StartsWith(type, StringComparison.Ordinal)));
    }

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Text.Json;
        using System.Text.Json.Serialization.Metadata;

        namespace Fixture;

        public abstract class Animal { public string Name { get; set; } = ""; }
        public sealed class Dog : Animal { }
        public sealed class Cat : Animal { }

        public static class EntryPoint
        {
            private sealed class Resolver : IJsonTypeInfoResolver
            {
                public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
                {
                    if (type == typeof(string)) return JsonMetadataServices.CreateValueInfo<string>(options, JsonMetadataServices.StringConverter);
                    if (type == typeof(List<Animal>))
                        return JsonMetadataServices.CreateListInfo<List<Animal>, Animal>(options, new() { ObjectCreator = static () => new List<Animal>(), ElementInfo = (JsonTypeInfo<Animal>)options.GetTypeInfo(typeof(Animal)) });
                    if (type == typeof(Animal))
                    {
                        var info = Object<Animal>(options, null);
                        info.PolymorphismOptions = new JsonPolymorphismOptions
                        {
                            DerivedTypes = { new JsonDerivedType(typeof(Dog), "dog"), new JsonDerivedType(typeof(Cat), 2) },
                        };
                        return info;
                    }
                    if (type == typeof(Dog)) return Object<Dog>(options, static () => new Dog());
                    if (type == typeof(Cat)) return Object<Cat>(options, static () => new Cat());
                    return null;
                }

                private static JsonTypeInfo<T> Object<T>(JsonSerializerOptions options, Func<T>? creator) where T : Animal =>
                    JsonMetadataServices.CreateObjectInfo<T>(options, new()
                    {
                        ObjectCreator = creator,
                        PropertyMetadataInitializer = _ => new[]
                        {
                            JsonMetadataServices.CreatePropertyInfo<string>(options, new()
                            {
                                IsProperty = true, IsPublic = true, DeclaringType = typeof(Animal), PropertyName = "Name",
                                PropertyTypeInfo = (JsonTypeInfo<string>)options.GetTypeInfo(typeof(string)),
                                Getter = static o => ((Animal)o).Name, Setter = static (o, v) => ((Animal)o).Name = v!,
                            }),
                        },
                    });
            }

            private static readonly JsonSerializerOptions s_options = new() { TypeInfoResolver = new Resolver() };

            // A boxed DateTime the program never formats: only a call site whose receivers include it would format it.
            private static readonly object s_stamp = DateTime.UnixEpoch;

            public static int Run(int input)
            {
                var info = (JsonTypeInfo<List<Animal>>)s_options.GetTypeInfo(typeof(List<Animal>));
                var json = JsonSerializer.Serialize(new List<Animal> { new Dog { Name = "Rex" }, new Cat { Name = "Tom" } }, info);
                var animals = JsonSerializer.Deserialize(json, info)!;
                return json.Length + animals.Count + (animals[1] is Cat ? 10 : 0) + (s_stamp.GetHashCode() & 1) + input;
            }
        }
        """;
}
