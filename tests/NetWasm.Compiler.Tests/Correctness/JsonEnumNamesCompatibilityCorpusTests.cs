// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// System.Text.Json writes and reads an enum by its values' names, which NetWasm's build of it takes from Enum.GetNames
// (stock reads each field's [JsonStringEnumMemberName] through member reflection, which NetWasm does not have): plain
// and [Flags] enums, with and without a naming policy, round-trip as desktop .NET 11 prints them. An enum with the
// attribute fails the build (JsonEnumMemberNameCompilationTests).
public sealed class JsonEnumNamesCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EnumNamesRoundTripAsOnDesktop() =>
        runner.Run(new(
            "JsonEnumNamesCompatibilityCorpus",
            "NetWasm.Correctness.JsonEnumNames",
            Source,
            [0, 1, 2, 3])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            FeatureSwitches = JsonPolymorphismCompatibilityCorpusTests.SdkJsonSwitches,
            // Reading a name matches it with a Regex, whose timeout reads the platform's monotonic clock.
            RequiresReactor = true,
        });

    private const string Source = """
        using System;
        using System.Text.Json;
        using System.Text.Json.Serialization;
        using System.Text.Json.Serialization.Metadata;

        namespace NetWasm.Correctness.JsonEnumNames;

        public enum Shade { Light, Dark, Darker = 7 }

        [Flags]
        public enum Access { None = 0, Read = 1, Write = 2, Execute = 4, ReadWrite = Read | Write }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            private static JsonTypeInfo<T> Named<T>(JsonNamingPolicy? policy) where T : struct, Enum
            {
                var options = new JsonSerializerOptions { TypeInfoResolver = new DefaultResolver() };
                var converter = new JsonStringEnumConverter<T>(policy).CreateConverter(typeof(T), options)!;
                return JsonMetadataServices.CreateValueInfo<T>(options, converter);
            }

            private sealed class DefaultResolver : IJsonTypeInfoResolver
            {
                public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options) => null;
            }

            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var c in text) hash = unchecked(hash * 31 + c);
                return hash & 0x7FFFFFFF;
            }

            private static string RoundTrip<T>(T value, JsonNamingPolicy? policy) where T : struct, Enum
            {
                var info = Named<T>(policy);
                var text = JsonSerializer.Serialize(value, info);
                return text + "=" + JsonSerializer.Deserialize(text, info);
            }

            public static int Run(int input) => input switch
            {
                0 => Hash(RoundTrip(Shade.Light, null) + RoundTrip(Shade.Darker, null) + RoundTrip((Shade)3, null)),
                1 => Hash(RoundTrip(Access.ReadWrite, null) + RoundTrip(Access.Read | Access.Execute, null) + RoundTrip(Access.None, null)),
                2 => Hash(RoundTrip(Shade.Dark, JsonNamingPolicy.CamelCase) + RoundTrip(Access.ReadWrite | Access.Execute, JsonNamingPolicy.SnakeCaseUpper)),
                _ => Hash(JsonSerializer.Deserialize("\"darker\"", Named<Shade>(null)).ToString() +
                    JsonSerializer.Deserialize("\"read, write\"", Named<Access>(null)).ToString()),
            };
        }
        """;
}
