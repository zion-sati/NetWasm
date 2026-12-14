// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Text.Json/tests/Common/ExtensionDataTests.cs,
// over source-generated metadata.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.Json.Tests;

public sealed class ReadOnlyObjectExtensionData
{
    public int MyInt { get; set; }

    [JsonExtensionData]
    public IReadOnlyDictionary<string, object> MyOverflow { get; set; } = new Dictionary<string, object>
    {
        ["ExistingKey"] = JsonDocument.Parse("\"ExistingValue\"").RootElement,
        ["KeyToOverwrite"] = JsonDocument.Parse("\"OldValue\"").RootElement,
    };
}

public sealed class ReadOnlyElementExtensionData
{
    public int MyInt { get; set; }

    [JsonExtensionData]
    public IReadOnlyDictionary<string, JsonElement> MyOverflow { get; set; } = new Dictionary<string, JsonElement>
    {
        ["ExistingKey"] = JsonDocument.Parse("\"ExistingValue\"").RootElement,
        ["KeyToOverwrite"] = JsonDocument.Parse("\"OldValue\"").RootElement,
    };
}

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(ReadOnlyObjectExtensionData))]
[JsonSerializable(typeof(ReadOnlyElementExtensionData))]
public partial class ReadOnlyExtensionDataContext : JsonSerializerContext;

// Extension data declared as IReadOnlyDictionary and already holding a Dictionary is filled in place, keeping what it
// held; one holding a read-only dictionary is left untouched, and the property is set once to a new dictionary seeded
// from it.
public sealed class ReadOnlyExtensionDataTests
{
    private const string Json = """{"MyIntMissing":2, "KeyToOverwrite":"NewValue", "MyInt":1}""";

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ObjectValuesArePreserved(bool useReadOnlyDictionary)
    {
        var instance = new ReadOnlyObjectExtensionData();
        if (useReadOnlyDictionary)
        {
            instance.MyOverflow = new ReadOnlyDictionary<string, object>((IDictionary<string, object>)instance.MyOverflow);
        }

        IReadOnlyDictionary<string, object> original = instance.MyOverflow;
        int assignments = 0;
        var options = Options(typeof(ReadOnlyObjectExtensionData), () => instance, () => assignments++);

        var obj = JsonSerializer.Deserialize(
            Json, (JsonTypeInfo<ReadOnlyObjectExtensionData>)options.GetTypeInfo(typeof(ReadOnlyObjectExtensionData)))!;

        await Assert.That(obj.MyOverflow).IsNotNull();
        await Assert.That(obj.MyInt).IsEqualTo(1);
        await Assert.That(assignments).IsEqualTo(useReadOnlyDictionary ? 1 : 0);
        if (useReadOnlyDictionary)
        {
            await Assert.That(ReferenceEquals(original, obj.MyOverflow)).IsFalse();
            await Assert.That(original.Count).IsEqualTo(2);
            await Assert.That(((JsonElement)original["KeyToOverwrite"]).GetString()).IsEqualTo("OldValue");
        }
        else
        {
            await Assert.That(ReferenceEquals(original, obj.MyOverflow)).IsTrue();
        }

        await Assert.That(((JsonElement)obj.MyOverflow["ExistingKey"]).GetString()).IsEqualTo("ExistingValue");
        await Assert.That(((JsonElement)obj.MyOverflow["MyIntMissing"]).GetInt32()).IsEqualTo(2);
        await Assert.That(((JsonElement)obj.MyOverflow["KeyToOverwrite"]).GetString()).IsEqualTo("NewValue");
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ElementValuesArePreserved(bool useReadOnlyDictionary)
    {
        var instance = new ReadOnlyElementExtensionData();
        if (useReadOnlyDictionary)
        {
            instance.MyOverflow = new ReadOnlyDictionary<string, JsonElement>((IDictionary<string, JsonElement>)instance.MyOverflow);
        }

        IReadOnlyDictionary<string, JsonElement> original = instance.MyOverflow;
        int assignments = 0;
        var options = Options(typeof(ReadOnlyElementExtensionData), () => instance, () => assignments++);

        var obj = JsonSerializer.Deserialize(
            Json, (JsonTypeInfo<ReadOnlyElementExtensionData>)options.GetTypeInfo(typeof(ReadOnlyElementExtensionData)))!;

        await Assert.That(obj.MyOverflow).IsNotNull();
        await Assert.That(obj.MyInt).IsEqualTo(1);
        await Assert.That(assignments).IsEqualTo(useReadOnlyDictionary ? 1 : 0);
        if (useReadOnlyDictionary)
        {
            await Assert.That(ReferenceEquals(original, obj.MyOverflow)).IsFalse();
            await Assert.That(original.Count).IsEqualTo(2);
            await Assert.That(original["KeyToOverwrite"].GetString()).IsEqualTo("OldValue");
        }
        else
        {
            await Assert.That(ReferenceEquals(original, obj.MyOverflow)).IsTrue();
        }

        await Assert.That(obj.MyOverflow["ExistingKey"].GetString()).IsEqualTo("ExistingValue");
        await Assert.That(obj.MyOverflow["MyIntMissing"].GetInt32()).IsEqualTo(2);
        await Assert.That(obj.MyOverflow["KeyToOverwrite"].GetString()).IsEqualTo("NewValue");
    }

    // The type's metadata creates the given instance and counts the extension data property's assignments.
    private static JsonSerializerOptions Options(Type type, Func<object> create, Action assigned) => new()
    {
        TypeInfoResolver = ReadOnlyExtensionDataContext.Default.WithAddedModifier(typeInfo =>
        {
            if (typeInfo.Type != type)
            {
                return;
            }

            typeInfo.CreateObject = create;
            JsonPropertyInfo property = typeInfo.Properties.Single(p => p.IsExtensionData);
            Action<object, object?> setter = property.Set!;
            property.Set = (obj, value) =>
            {
                assigned();
                setter(obj, value);
            };
        }),
    };
}
