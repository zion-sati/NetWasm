// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Text.Json/tests/Common/UnionTests.cs
// (.NET 11.0.1), over source-generated metadata.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.Json.Tests;

public union ClassifiedUnion(int, string);

public class ClassifiedAnimal;

public class ClassifiedDog : ClassifiedAnimal;

public class ClassifiedLab : ClassifiedDog;

// Both cases serialize as JSON objects, so the union needs a custom classifier, which each test sets.
#pragma warning disable SYSLIB1227
public union ClassifiedHierarchyUnion(ClassifiedAnimal, ClassifiedDog);
#pragma warning restore SYSLIB1227

public union ClassifiedNullableUnion(int?);

public class UndeclaredCase;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(ClassifiedUnion))]
[JsonSerializable(typeof(ClassifiedHierarchyUnion))]
[JsonSerializable(typeof(ClassifiedNullableUnion))]
[JsonSerializable(typeof(UndeclaredCase))]
[JsonSerializable(typeof(bool))]
public partial class UnionClassifierContext : JsonSerializerContext;

// A custom type classifier's result must be one of the union's declared case types, as its metadata lists them after
// any modifier: any other type (none, a type the union does not declare, a subtype of a declared case, void, an open
// generic) is a JsonException naming the union and the type, raised before the type's metadata is resolved or the
// union constructed.
public sealed class UnionClassifierTests
{
    [Test]
    [Arguments(null, "42", false)]
    [Arguments(typeof(bool), "true", false)]
    [Arguments(typeof(int?), "42", false)]
    [Arguments(typeof(UndeclaredCase), "{}", false)]
    [Arguments(typeof(List<>), "[]", false)]
    [Arguments(typeof(void), "{}", false)]
    [Arguments(null, "42", true)]
    [Arguments(typeof(bool), "true", true)]
    [Arguments(typeof(UndeclaredCase), "{}", true)]
    public async Task AnUndeclaredCaseTypeThrowsBeforeResolvingItsMetadata(Type? caseType, string json, bool streaming)
    {
        bool caseMetadataResolved = false;
        bool constructorInvoked = false;
        var options = Options(typeInfo =>
        {
            if (typeInfo.Type == typeof(ClassifiedUnion))
            {
                typeInfo.TypeClassifier = (ref Utf8JsonReader _) => caseType;
                typeInfo.UnionConstructor = (_, _) =>
                {
                    constructorInvoked = true;
                    return new ClassifiedUnion(42);
                };
            }
            else if (typeInfo.Type == caseType)
            {
                caseMetadataResolved = true;
            }
        });

        JsonException? exception = await Throws(() => Read<ClassifiedUnion>(json, options, streaming));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Message.Contains(nameof(ClassifiedUnion), StringComparison.Ordinal)).IsTrue();
        if (caseType is not null)
        {
            await Assert.That(exception.Message.Contains(caseType.ToString(), StringComparison.Ordinal)).IsTrue();
        }

        await Assert.That(caseMetadataResolved).IsFalse();
        await Assert.That(constructorInvoked).IsFalse();
    }

    [Test]
    public async Task AnUndeclaredSubtypeOfADeclaredCaseThrows()
    {
        var options = Options(typeInfo =>
        {
            if (typeInfo.Type == typeof(ClassifiedHierarchyUnion))
            {
                typeInfo.TypeClassifier = static (ref Utf8JsonReader _) => typeof(ClassifiedLab);
            }
        });

        JsonException? exception = await Throws(() => Read<ClassifiedHierarchyUnion>("{}", options, streaming: false));

        await Assert.That(exception).IsNotNull();
        await Assert.That(exception!.Message.Contains(nameof(ClassifiedHierarchyUnion), StringComparison.Ordinal)).IsTrue();
        await Assert.That(exception.Message.Contains(nameof(ClassifiedLab), StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task TheClassifierSeesTheModifiedCases(bool addCase)
    {
        var options = Options(typeInfo =>
        {
            if (typeInfo.Type == typeof(ClassifiedUnion))
            {
                if (addCase)
                {
                    typeInfo.UnionCases.Add(new JsonUnionCaseInfo(typeof(UndeclaredCase)));
                }

                typeInfo.TypeClassifier = static (ref Utf8JsonReader _) => typeof(UndeclaredCase);
                typeInfo.UnionConstructor = static (_, _) => new ClassifiedUnion("custom");
            }
        });

        if (addCase)
        {
            ClassifiedUnion result = await Read<ClassifiedUnion>("{}", options, streaming: true);
            await Assert.That(GetUnionValue(result)).IsEqualTo("custom");
        }
        else
        {
            await Assert.That(await Throws(() => Read<ClassifiedUnion>("{}", options, streaming: true))).IsNotNull();
        }
    }

    [Test]
    public async Task ARemovedCaseThrows()
    {
        var options = Options(typeInfo =>
        {
            if (typeInfo.Type == typeof(ClassifiedUnion))
            {
                typeInfo.UnionCases.Remove(typeInfo.UnionCases.Single(c => c.CaseType == typeof(int)));
                typeInfo.TypeClassifier = static (ref Utf8JsonReader _) => typeof(int);
            }
        });

        await Assert.That(await Throws(() => Read<ClassifiedUnion>("42", options, streaming: false))).IsNotNull();
    }

    [Test]
    public async Task ADeclaredNullableCaseDeserializes()
    {
        var options = Options(typeInfo =>
        {
            if (typeInfo.Type == typeof(ClassifiedNullableUnion))
            {
                typeInfo.TypeClassifier = static (ref Utf8JsonReader _) => typeof(int?);
            }
        });

        ClassifiedNullableUnion result = await Read<ClassifiedNullableUnion>("42", options, streaming: false);

        await Assert.That(GetUnionValue(result)).IsEqualTo(42);
    }

    private static object? GetUnionValue(IUnion union) => union.Value;

    private static JsonSerializerOptions Options(Action<JsonTypeInfo> modifier) => new()
    {
        TypeInfoResolver = UnionClassifierContext.Default.WithAddedModifier(modifier),
        DefaultBufferSize = 1,
    };

    private static async Task<T> Read<T>(string json, JsonSerializerOptions options, bool streaming)
    {
        var typeInfo = (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T));
        if (!streaming)
        {
            return JsonSerializer.Deserialize(json, typeInfo)!;
        }

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return (await JsonSerializer.DeserializeAsync(stream, typeInfo))!;
    }

    private static async Task<JsonException?> Throws<T>(Func<Task<T>> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (JsonException e)
        {
            return e;
        }
    }
}
