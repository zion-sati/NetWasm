// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Text.Json/tests/System.Text.Json.Tests/
// Serialization/CacheTests.cs (.NET 11.0.1, CVE-2026-136570), over source-generated metadata.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.Json.Tests;

public sealed class PropertyKeyLengthPoco
{
    // The declared name is irrelevant because the modifier replaces it.
    public string? Value { get; set; }
}

public sealed class PropertyCacheExtensionPoco
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Data { get; set; }
}

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(PropertyKeyLengthPoco))]
[JsonSerializable(typeof(PropertyCacheExtensionPoco))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, int>))]
public partial class PropertyNameCacheContext : JsonSerializerContext;

// A type's cache of property names read from JSON keeps names it does not map only up to 256 bytes of unescaped UTF-8,
// so a payload of long unknown names cannot grow it without bound; declared names, extension data and error paths are
// unaffected. Only the desktop lane can read the cache (see AssertCacheLength).
public sealed class PropertyNameCacheTests
{
    [Test]
    [Arguments(0, 256, false, true)]
    [Arguments(5, 0, false, true)]
    [Arguments(5, 256, false, true)]
    [Arguments(5, 257, false, false)]
    [Arguments(5, 256, true, true)]
    [Arguments(5, 257, true, false)]
    [Arguments(512, 256, false, true)]
    [Arguments(512, 257, false, false)]
    [Arguments(512, 256, true, true)]
    [Arguments(512, 257, true, false)]
    [Arguments(5, 65536, false, false)]
    [Arguments(5, 65536, true, false)]
    public async Task UnmappedNamesAreBounded(
        int declaredNameLength, int unmappedNameLength, bool caseInsensitive, bool expectedCached)
    {
        string declaredName = new('a', declaredNameLength);
        string unmappedName = new('b', unmappedNameLength);
        JsonSerializerOptions options = CreatePropertyNameOptions(declaredName, caseInsensitive);
        string json = Serialize(new Dictionary<string, string> { [unmappedName] = "42" });

        for (int i = 0; i < 2; i++)
        {
            await Assert.That(Deserialize(json, options).Value).IsNull();
            await AssertCachedNames(options, expectedCached ? 1 : 0);
        }

        json = Serialize(new Dictionary<string, string> { [declaredName] = "42" });
        await Assert.That(Deserialize(json, options).Value).IsEqualTo("42");
        await AssertCachedNames(options, expectedCached ? 2 : 1);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LongUnmappedNamesDoNotAccumulate(bool caseInsensitive)
    {
        JsonSerializerOptions options = CreatePropertyNameOptions(nameof(PropertyKeyLengthPoco.Value), caseInsensitive);
        string prefix = new('a', 509);

        for (int i = 0; i < 100; i++)
        {
            string unmappedName = prefix + i.ToString("D3");
            string json = Serialize(new Dictionary<string, string>
            {
                [nameof(PropertyKeyLengthPoco.Value)] = "42",
                [unmappedName] = "ignored",
            });

            await Assert.That(Deserialize(json, options).Value).IsEqualTo("42");
        }

        await AssertCachedNames(options, 1);
    }

    // The bound counts the name's unescaped UTF-8 bytes: 'é' takes two, and the serializer escapes both it and '\0'.
    [Test]
    [Arguments('b', 255, true)]
    [Arguments('b', 256, true)]
    [Arguments('b', 257, false)]
    [Arguments('é', 127, true)]
    [Arguments('é', 128, true)]
    [Arguments('é', 129, false)]
    [Arguments('\0', 255, true)]
    [Arguments('\0', 256, true)]
    [Arguments('\0', 257, false)]
    public async Task UnmappedNameBoundUsesUnescapedUtf8(char character, int nameLength, bool expectedCached)
    {
        string unmappedName = new(character, nameLength);
        JsonSerializerOptions options = CreatePropertyNameOptions(nameof(PropertyKeyLengthPoco.Value), caseInsensitive: false);
        string json = Serialize(new Dictionary<string, string> { [unmappedName] = "42" });

        await Assert.That(Deserialize(json, options).Value).IsNull();
        await AssertCachedNames(options, expectedCached ? 1 : 0);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LongDeclaredNamesAreNotCapped(bool caseInsensitive)
    {
        string declaredName = new('a', 512);
        string incomingName = caseInsensitive ? declaredName.ToUpperInvariant() : declaredName;
        JsonSerializerOptions options = CreatePropertyNameOptions(declaredName, caseInsensitive);
        string json = Serialize(new Dictionary<string, string> { [incomingName] = "42" });

        await Assert.That(Deserialize(json, options).Value).IsEqualTo("42");
        await AssertCachedNames(options, 1);
        await Assert.That(Deserialize(json, options).Value).IsEqualTo("42");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task LongUnmappedNamesPreserveExtensionData(bool async)
    {
        string propertyName = new('a', 1024);
        string json = JsonSerializer.Serialize(
            new Dictionary<string, int> { [propertyName] = 42 },
            PropertyNameCacheContext.Default.DictionaryStringInt32);
        var options = new JsonSerializerOptions
        {
            DefaultBufferSize = 16,
            TypeInfoResolver = PropertyNameCacheContext.Default,
        };
        var typeInfo = (JsonTypeInfo<PropertyCacheExtensionPoco>)options.GetTypeInfo(typeof(PropertyCacheExtensionPoco));

        PropertyCacheExtensionPoco? result;
        if (async)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
            result = await JsonSerializer.DeserializeAsync(stream, typeInfo);
        }
        else
        {
            result = JsonSerializer.Deserialize(json, typeInfo);
        }

        await Assert.That(result!.Data![propertyName].GetInt32()).IsEqualTo(42);
        await AssertCacheLength(typeInfo, 0);
    }

    [Test]
    public async Task LongUnmappedNamesPreserveErrorPaths()
    {
        string propertyName = new('a', 1024);
        string json = Serialize(new Dictionary<string, string> { [propertyName] = "42" });
        var options = new JsonSerializerOptions
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = PropertyNameCacheContext.Default,
        };

        JsonException? exception = null;
        try
        {
            Deserialize(json, options);
        }
        catch (JsonException e)
        {
            exception = e;
        }

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Path).IsEqualTo("$." + propertyName);
        await Assert.That(exception.Message.Contains(propertyName, StringComparison.Ordinal)).IsTrue();
    }

    // The options are locked, as JsonSerializer locks them on first use, so GetTypeInfo returns the one cached
    // metadata instance whose cache the tests read; while mutable, it resolves fresh metadata on every call.
    private static JsonSerializerOptions CreatePropertyNameOptions(string propertyName, bool caseInsensitive)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = caseInsensitive,
            TypeInfoResolver = PropertyNameCacheContext.Default.WithAddedModifier(typeInfo =>
            {
                if (typeInfo.Type == typeof(PropertyKeyLengthPoco))
                {
                    typeInfo.Properties[0].Name = propertyName;
                }
            }),
        };
        options.MakeReadOnly();
        return options;
    }

    private static string Serialize(Dictionary<string, string> value) =>
        JsonSerializer.Serialize(value, PropertyNameCacheContext.Default.DictionaryStringString);

    private static PropertyKeyLengthPoco Deserialize(string json, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize(json, (JsonTypeInfo<PropertyKeyLengthPoco>)options.GetTypeInfo(typeof(PropertyKeyLengthPoco)))
        ?? throw new InvalidOperationException("the payload deserialized to null");

    private static Task AssertCachedNames(JsonSerializerOptions options, int expected) =>
        AssertCacheLength(options.GetTypeInfo(typeof(PropertyKeyLengthPoco)), expected);

    // The cache is a private array of System.Text.Json's internal PropertyRef, which upstream's test reads through
    // reflection. NetWasm cannot read it: it does not look fields up by name at run time, and UnsafeAccessorType does
    // not apply to field accessors (desktop .NET rejects it too). So only the desktop lane checks the cache's length;
    // both lanes check what deserialization returns.
#if NETWASM
    private static Task AssertCacheLength(JsonTypeInfo typeInfo, int expected) => Task.CompletedTask;
#else
    private static async Task AssertCacheLength(JsonTypeInfo typeInfo, int expected)
    {
        FieldInfo cache = typeof(JsonTypeInfo).GetField("_utf8PropertyCache", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("System.Text.Json has no _utf8PropertyCache field");
        await Assert.That(((Array)cache.GetValue(typeInfo)!).Length).IsEqualTo(expected);
    }
#endif
}
