// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Fields;
using NetWasm.Compiler.Metadata.Tests.Assemblies;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Fields;

public sealed class FieldInitialDataReaderTests
{
    [Fact]
    public void AFieldsDataHasItsTypesSize()
    {
        using var assembly = CompiledAssembly.Of("""
            public static class Data
            {
                public static System.ReadOnlySpan<byte> Three => new byte[] { 1, 2, 3 };
                public static System.ReadOnlySpan<byte> Five => new byte[] { 1, 2, 3, 4, 5 };
                public static int[] Longs() => new int[] { 1, 2, 3 };
                public static int Plain;
            }
            """);
        var definitions = assembly.Definitions();
        var expected = definitions.Fields.ToDictionary(pair => pair.Key, pair => pair.Value.InitialData.ToArray());
        foreach (var (token, field) in definitions.Fields.ToArray()) definitions.Fields[token] = field with { InitialData = [] };

        new FieldInitialDataReader().Read(assembly.Image, definitions);

        Assert.All(definitions.Fields, pair => Assert.Equal(expected[pair.Key], pair.Value.InitialData.ToArray()));
        Assert.Contains(definitions.Fields.Values, field => field.InitialData.AsSpan().SequenceEqual((byte[])[1, 2, 3]));
        Assert.Contains(definitions.Fields.Values, field => field.InitialData.AsSpan().SequenceEqual((byte[])[1, 2, 3, 4, 5]));
        Assert.Contains(definitions.Fields.Values, field => field.InitialData.AsSpan().SequenceEqual((byte[])[1, 0, 0, 0, 2, 0, 0, 0, 3, 0, 0, 0]));
        Assert.Empty(definitions.Fields.Values.Single(field => field.Name == "Plain").InitialData);
        Assert.Throws<ArgumentNullException>("image", () => new FieldInitialDataReader().Read(null!, definitions));
        Assert.Throws<ArgumentNullException>("definitions", () => new FieldInitialDataReader().Read(assembly.Image, null!));
    }
}
