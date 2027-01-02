// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Text.Json;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeIdentityJsonConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new TypeIdentityJsonConverter() } };
    private static readonly CliTypeIdentity Item = CliTypeIdentity.Named(new("App"), "Shapes", "Item", true);

    [Fact]
    public void AnInstantiationAndAnArrayComeBackWhole()
    {
        foreach (var type in new[] { Item, CliTypeIdentity.SzArray(Item), CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new("App"), "", "Box`1", false), [CliTypeIdentity.SzArray(Item)]) })
            Assert.Equal(type, JsonSerializer.Deserialize<CliTypeIdentity>(JsonSerializer.Serialize(type, Options), Options));
    }

    // A kept file that names no type where it has to is not used.
    [Fact]
    public void AMissingTypeIsRefused()
    {
        var units = UnitModelWriter.Rent();
        units.Type(null);
        var none = $"\"{Convert.ToBase64String(units.ToArray())}\"";
        UnitModelWriter.Return(units);

        Assert.Equal("The type is missing.", Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CliTypeIdentity>(none, Options)).Message);
    }

    [Fact]
    public void NeedsAWriterAndAType()
    {
        Assert.Throws<ArgumentNullException>("writer", () => new TypeIdentityJsonConverter().Write(null!, Item, Options));
        using var writer = new Utf8JsonWriter(new System.IO.MemoryStream());
        Assert.Throws<ArgumentNullException>("value", () => new TypeIdentityJsonConverter().Write(writer, null!, Options));
    }
}
