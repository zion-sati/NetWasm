// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MemberExecution;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis.MemberExecution;

public sealed class StringCreationMethodResolverTests
{
    private readonly ExecutionPlannerFixture _f = new();

    private StringCreationMethodResolver Resolver() => new(_f, _f, _f, _f);

    [Fact]
    public void ResolvesTheStaticCtorOfTheSameParametersOnce()
    {
        var constructor = _f.Method(1, ".ctor", parameters: [Scalar, Scalar]);
        var match = _f.Method(4, "Ctor", isStatic: true, parameters: [Scalar, Scalar]);
        _f.RegisterType("System.String", constructor,
            _f.Method(2, "Ctor", isStatic: true, parameters: [Scalar]),
            _f.Method(3, "Ctor", parameters: [Scalar, Scalar]),
            match,
            _f.Method(5, "Other", isStatic: true, parameters: [Scalar, Scalar]));
        var resolver = Resolver();

        Assert.Same(match, resolver.Resolve(constructor.Definition, 5));
        Assert.Same(match, resolver.Resolve(constructor.Definition, 9));
        Assert.Equal(["System.String"], _f.Lookups);
    }

    [Fact]
    public void AConstructorWithoutACtorFailsAtItsInstruction()
    {
        var constructor = _f.Method(1, ".ctor", parameters: [Scalar]);
        _f.RegisterType("System.String", constructor);

        var error = Assert.Throws<CompilerException>(() => Resolver().Resolve(constructor.Definition, 5));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
        Assert.Equal(5, error.Diagnostic.IlOffset);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndConstructors()
    {
        Assert.Throws<ArgumentNullException>(() => new StringCreationMethodResolver(null!, _f, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new StringCreationMethodResolver(_f, null!, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new StringCreationMethodResolver(_f, _f, null!, _f));
        Assert.Throws<ArgumentNullException>(() => new StringCreationMethodResolver(_f, _f, _f, null!));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, 0));
    }
}

public sealed class NullableCreationMethodResolverTests
{
    private readonly ExecutionPlannerFixture _f = new();

    private NullableCreationMethodResolver Resolver() => new(_f, _f, _f, _f);

    [Fact]
    public void ResolvesTheNullablesConversionFromItsValueForItsOwnArgument()
    {
        var nullable = CliTypeIdentity.GenericInstantiation(Type("Maybe`1", valueType: true), [Scalar]);
        var conversion = _f.Method(3, "op_Implicit", isStatic: true);
        _f.Definitions[nullable] = _f.RegisterType("Fixture.Maybe",
            _f.Method(1, ".ctor"), _f.Method(2, "op_Explicit", isStatic: true), conversion);

        var resolved = Resolver().Resolve(nullable);

        Assert.Equal(conversion.Definition, resolved.Definition);
        Assert.Equal(nullable, resolved.DeclaringType);
        Assert.Equal([Scalar], Assert.Single(_f.Resolutions).Context!.Value.TypeArguments);
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndTypes()
    {
        Assert.Throws<ArgumentNullException>(() => new NullableCreationMethodResolver(null!, _f, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new NullableCreationMethodResolver(_f, null!, _f, _f));
        Assert.Throws<ArgumentNullException>(() => new NullableCreationMethodResolver(_f, _f, null!, _f));
        Assert.Throws<ArgumentNullException>(() => new NullableCreationMethodResolver(_f, _f, _f, null!));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!));
    }
}
