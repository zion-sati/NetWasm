// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Tests.Analysis.Attributes;

public sealed class AskedAnnotationReaderTests
{
    private const string Services = "System.Runtime.CompilerServices";
    private static readonly AssemblyIdentity App = new("App");
    private static readonly CliTypeIdentity Object = Named("System", "Object"), Any = Named("System", "Attribute"), Mark = Named("", "Mark"), Target = Named("Example", "Decorated");
    private static readonly AttributeQueryResult None = new AttributeRetrievalResult([]);

    private readonly AskedAnnotationReader _reader = new(new Definitions(), Object, Any);

    // An assembly may have the two attributes itself.
    [Theory]
    [InlineData("System", "Object")]
    [InlineData("System", "Attribute")]
    [InlineData(Services, "NullableAttribute")]
    [InlineData(Services, "NullableContextAttribute")]
    [InlineData(Services, "ExtensionAttribute")]
    public void AQueryThatTakesThemAsksTheTypeForThem(string space, string filter) =>
        Assert.Equal(new(MemberLookupKind.Annotations, "Decorated"), _reader.Read(new(Target, Named(space, filter), None, None)));

    [Fact]
    public void AQueryOfAnotherAttributeDoesNot() => Assert.Null(_reader.Read(new(Target, Mark, None, None)));

    // A type that only the running program knows may be any.
    [Fact]
    public void AQueryOfAnyTypeAsksEach()
    {
        Assert.Equal(new(MemberLookupKind.Annotations, null), _reader.Read(new(null, Named(Services, "NullableAttribute"), None, None)));
        Assert.Null(_reader.Read(new(null, Mark, None, None)));
    }

    [Theory]
    [InlineData("System", "Object", true)]
    [InlineData("System", "Attribute", true)]
    [InlineData(Services, "ExtensionAttribute", true)]
    [InlineData(Services, "NullableContextAttribute", false)]
    [InlineData("Example", "ExtensionAttribute", false)]
    public void AnAssemblyIsAskedOnlyForTheMarkOfItsExtensionMethods(string space, string filter, bool isAsked) =>
        Assert.Equal(isAsked ? new(MemberLookupKind.ExtensionMark, "App") : null, _reader.Read(new(null, Named(space, filter), None, None) { TargetAssembly = App }));

    // Its query says neither type nor assembly.
    [Fact]
    public void AModuleKeepsItsOwn() => Assert.Null(_reader.Read(new(null, Object, None, None)));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("definitions", () => new AskedAnnotationReader(null!, Object, Any));
        Assert.Throws<ArgumentNullException>("objectType", () => new AskedAnnotationReader(new Definitions(), null!, Any));
        Assert.Throws<ArgumentNullException>("attributeType", () => new AskedAnnotationReader(new Definitions(), Object, null!));
        Assert.Throws<ArgumentNullException>("query", () => _reader.Read(null!));
    }

    private static CliTypeIdentity Named(string space, string name) => CliTypeIdentity.Named(App, space, name, false);

    private sealed class Definitions : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => new(new(App, 0x02000001), "Example", type == Target ? "Decorated" : "Other", false, [], []);
    }
}
