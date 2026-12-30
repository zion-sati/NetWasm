// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class StructComparisonCallReaderTests : IDisposable
{
    private readonly LoadedFields _program = new("""
        public struct Own { public int Number; public override bool Equals(object other) => false; public override int GetHashCode() => 0; }
        public struct Name { public Own Text; public int Length; }
        public struct Pair { public int First; public int Second; }
        """);

    public void Dispose() => _program.Dispose();

    // The field whose type has methods of its own answers with them. The numbers are compared in place, and an object by a method of the core library.
    [Theory]
    [InlineData("Name", "Equals", "FieldEquals EqualsByFirst")]
    [InlineData("Name", "GetHashCode", "FieldHashCode GetValueHashCode")]
    [InlineData("Pair", "Equals", "EqualsByFirst")]
    [InlineData("Name", "ToString", null)]
    public void AComparisonCallsTheMethodsOfTheFields(string type, string method, string? calls)
    {
        var called = Factory().Create(_program.Metadata, _program.Services).Read(new(Type(type), Method(method)));

        Assert.Equal(calls, called is null ? null : string.Join(' ', called.Select(static one => one.Definition.Name)));
        Assert.All((called ?? []).SkipLast(1), static one => Assert.Equal("StructFieldComparison", one.DeclaringType.FullName!.Split('.')[^1]));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var fake = new Fake();

        Assert.Throws<ArgumentNullException>("comparisons", () => new StructComparisonCallReader(null!, fake, fake));
        Assert.Throws<ArgumentNullException>("fields", () => new StructComparisonCallReader(fake, null!, fake));
        Assert.Throws<ArgumentNullException>("helpers", () => new StructComparisonCallReader(fake, fake, null!));
        Assert.Throws<ArgumentNullException>("answer", () => new StructComparisonCallReader(fake, fake, fake).Read(null!));
        Assert.Throws<ArgumentNullException>("comparisons", () => new StructComparisonCallReaderFactory(null!, new NullableTypeResolver(), _program.Service<ITypeFinderFactory>()));
        Assert.Throws<ArgumentNullException>("nullables", () => new StructComparisonCallReaderFactory(new StructComparisonResolverFactory(), null!, _program.Service<ITypeFinderFactory>()));
        Assert.Throws<ArgumentNullException>("finders", () => new StructComparisonCallReaderFactory(new StructComparisonResolverFactory(), new NullableTypeResolver(), null!));
        Assert.Throws<ArgumentNullException>("program", () => Factory().Create(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => Factory().Create(_program.Metadata, null!));
    }

    private StructComparisonCallReaderFactory Factory() => new(new StructComparisonResolverFactory(), new NullableTypeResolver(), _program.Service<ITypeFinderFactory>());

    private CliTypeIdentity Type(string name) => CliTypeIdentity.FromDefinition(_program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name));

    private MethodInstanceModel Method(string name)
    {
        var owner = _program.Metadata.Types.Single(static type => type.FullName == "System.ValueType");
        var method = owner.Methods.Select(_program.Services.Methods.GetMethod).Single(method => method.Name == name);
        return new(method, CliTypeIdentity.FromDefinition(owner), [], method.Signature);
    }

    private sealed class Fake : IStructComparisonResolver, IComparedFieldMethodReader, IIntrinsicHelperResolver
    {
        public StructComparison? Resolve(MethodInstanceModel method) => null;

        public IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, StructComparison comparison) => [];

        MethodInstanceModel? IIntrinsicHelperResolver.Resolve(RuntimeIntrinsic intrinsic) => null;
    }
}
