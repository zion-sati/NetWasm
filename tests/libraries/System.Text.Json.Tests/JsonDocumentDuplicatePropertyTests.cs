// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Adapted from dotnet/dotnet v11.0.101's src/runtime/src/libraries/System.Text.Json/tests/System.Text.Json.Tests/
// JsonDocumentTests.cs (.NET 11.0.1, CVE-2026-136570).

using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using TUnit.Assertions;
using TUnit.Core;

namespace NetWasm.System.Text.Json.Tests;

// With duplicate properties disallowed, the property-name set of an object of more than 10,000 properties is too
// large to keep for the next object; an object that follows it with an escaped property name builds a new set, so the
// document parses.
public sealed class JsonDocumentDuplicatePropertyTests
{
    private static readonly JsonDocumentOptions NoDuplicateProperties = new() { AllowDuplicateProperties = false };

    [Test]
    public async Task ALargeObjectFollowedByAnEscapedPropertyParses()
    {
        const int PropertyCount = 10_001;
        string json = $"[{CreatePayload(PropertyCount, 0, "notduplicate")},{{\"\\u0061\":1}}]";

        using JsonDocument document = JsonDocument.Parse(json, NoDuplicateProperties);

        await Assert.That(document.RootElement.GetArrayLength()).IsEqualTo(2);
    }

    private static string CreatePayload(int count, int insertPosition, string insertProperty)
    {
        StringBuilder builder = new();
        builder.Append('{');
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                builder.AppendLine(",");
            }

            builder.Append(i == insertPosition ? $"""  "{insertProperty}":1""" : $"""  "p{i}":1""");
        }

        builder.Append('}');
        return builder.ToString();
    }
}
