// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DeclaredAttributeTypeReaderTests
{
    private const string Source = """
        using System;

        public class OneAttribute : Attribute { }
        public class TwoAttribute : Attribute { }
        public class TagAttribute<T> : Attribute { }

        public class Plain { public int Number { get; set; } }
        [One] public class Marked { }
        public class Derived : Marked { }
        [Tag<int>] public struct Tagged { }
        public class Held { [Two] public int Number => 1; public int Other => 2; }
        [One] public class Both : Held { }
        public class Generic<T> { [Two] public T Value => default; }
        public class Closed : Generic<int> { }
        [Serializable] public struct Flagged { }
        [Serializable] public class FlaggedBase { }
        public class Later : FlaggedBase { }
        """;

    [Theory]
    [InlineData("Plain")]
    [InlineData("Marked", "OneAttribute")]
    [InlineData("Derived", "OneAttribute")]
    [InlineData("Tagged", "TagAttribute`1<primitive:i4>")]
    [InlineData("Held", "TwoAttribute")]
    [InlineData("Both", "OneAttribute", "TwoAttribute")]
    [InlineData("Closed", "TwoAttribute")]
    [InlineData("Flagged", "System.SerializableAttribute")]
    [InlineData("Later")]
    public void ReadsWhatTheTypeItsBasesAndTheirPropertiesDeclare(string name, params string[] expected)
    {
        using var program = new LoadedFields(Source);
        var type = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata)
            .GetTypeIdentity(program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name).Key);

        // The library's own base types have some of their own.
        var found = program.Service<IDeclaredAttributeTypeReader>().Read(type, program.Metadata, program.Services)
            .Where(static attribute => attribute.Assembly?.Name == "App" || attribute.ElementType is not null || attribute.FullName == "System.SerializableAttribute")
            .Select(static attribute => attribute.ElementType is { } definition ? $"{definition.FullName}<{string.Join(",", attribute.TypeArguments)}>" : attribute.FullName);

        Assert.Equal(expected, found);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var (types, properties) = (new CustomAttributeDescriptorReaderFactory(), new PropertyAttributeDescriptorReaderFactory());
        var (bases, identities, finders) = (program.Service<IMetadataIdentityBaseTypeResolverFactory>(), program.Service<ITypeIdentityResolverFactory>(), program.Service<ITypeFinderFactory>());
        var reader = new DeclaredAttributeTypeReader(types, properties, bases, identities, finders);
        var type = identities.Create(program.Metadata).GetTypeIdentity(program.Metadata.Types.First().Key);

        Assert.Throws<ArgumentNullException>("typeAttributes", () => new DeclaredAttributeTypeReader(null!, properties, bases, identities, finders));
        Assert.Throws<ArgumentNullException>("propertyAttributes", () => new DeclaredAttributeTypeReader(types, null!, bases, identities, finders));
        Assert.Throws<ArgumentNullException>("bases", () => new DeclaredAttributeTypeReader(types, properties, null!, identities, finders));
        Assert.Throws<ArgumentNullException>("identities", () => new DeclaredAttributeTypeReader(types, properties, bases, null!, finders));
        Assert.Throws<ArgumentNullException>("finders", () => new DeclaredAttributeTypeReader(types, properties, bases, identities, null!));
        Assert.Throws<ArgumentNullException>("type", () => reader.Read(null!, program.Metadata, program.Services).Count());
        Assert.Throws<ArgumentNullException>("snapshot", () => reader.Read(type, null!, program.Services).Count());
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(type, program.Metadata, null!).Count());
    }
}
