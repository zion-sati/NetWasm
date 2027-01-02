// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.ExecutionPlannerFixture;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class FormattedTextBodyNamerTests
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Formattable = CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "IFormattable", isValueType: false);

    [Fact]
    public void NamesTheMethodForFormattedText()
    {
        var f = new ExecutionPlannerFixture();

        Assert.Equal("DispatchFormattedToString", Create().Name(f.Method(1, "ToString", Formattable, parameters: [Object, Object])));
    }

    [Fact]
    public void AnyOtherDeclarationIsForTheOthers()
    {
        var f = new ExecutionPlannerFixture();

        Assert.Equal("DispatchToString", Create().Name(f.Method(1, "ToString", Object)));
        Assert.Null(Create().Name(f.Method(2, "Other", Formattable)));
        // A program's own interface of that name.
        Assert.Null(Create().Name(f.Method(3, "ToString", CliTypeIdentity.Named(new("Program"), "System", "IFormattable", isValueType: false), parameters: [Object, Object])));
    }

    // Any other build keeps the calls as they are.
    [Theory]
    [InlineData(ProgramTypesPolicy.Open, "DispatchFormattedToString")]
    [InlineData(ProgramTypesPolicy.Closed, null)]
    public void OnlyABuildThatTakesEditsSharesIt(ProgramTypesPolicy types, string? expected)
    {
        var f = new ExecutionPlannerFixture();
        f.RegisterType("System.Runtime.CompilerServices.SharedObjectDispatch",
            f.Method(8, "DispatchToString", Object, isStatic: true), f.Method(9, "DispatchFormattedToString", Object, isStatic: true));

        var resolver = SharedObjectDispatchResolverFactory.Create(f, f, f, f, types);

        Assert.Equal(expected, resolver.Resolve(f.Method(1, "ToString", Formattable, parameters: [Object, Object]))?.Definition.Name);
        Assert.Equal("DispatchToString", resolver.Resolve(f.Method(2, "ToString", Object))?.Definition.Name);
    }

    [Fact]
    public void RejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new FormattedTextBodyNamer(null!));
        Assert.Throws<ArgumentNullException>(() => Create().Name(null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectMethodBodyNamer().Name(null!));
    }

    private static FormattedTextBodyNamer Create() => new(new ObjectMethodBodyNamer());
}
