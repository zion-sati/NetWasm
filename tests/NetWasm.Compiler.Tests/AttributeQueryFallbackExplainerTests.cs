// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Why an attribute query went unanswered and what would let it be answered, for each kind of fallback, and what the
// query does when it is reached.
public sealed class AttributeQueryFallbackExplainerTests
{
    private static readonly AssemblyIdentity Assembly = new("Explainer");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixtures", "Owner", false);

    private readonly AttributeQueryFallbackExplainer _explainer = new();

    [Theory]
    [InlineData("UnbuildableAttribute", "a detail",
        "it may select an attribute NetWasm cannot build: a detail",
        "Filter by the sealed attribute type the code needs, or fix the attribute the reason names.")]
    [InlineData("UnbuildableRunTimeAttribute", "a detail",
        "an attribute it selects on a type the program has at run time cannot be built: a detail",
        "Fix the attribute the reason names.")]
    [InlineData("RunTimeFilter", null,
        "its filter is not a Type the compile knows",
        "Pass the attribute type with typeof, or use the generic overload.")]
    [InlineData("EveryAttribute", null,
        "its target is a Type known only at run time and its filter takes every attribute, which would build every attribute of every type the program has",
        "Filter by the attribute type the code needs.")]
    [InlineData("MemberTarget", null,
        "its target is a member the compile cannot prove to be a Type; NetWasm answers attribute queries on types, assemblies and modules",
        "Query the Type itself.")]
    [InlineData("ProviderTarget", null,
        "its target is an ICustomAttributeProvider the compile cannot prove to be a Type, an assembly or a module",
        "Query the Type, assembly or module itself.")]
    [InlineData("RunTimeAssembly", "a detail",
        "its target is an assembly known only at run time and a detail",
        "Query typeof(T).Assembly or Assembly.GetExecutingAssembly().")]
    [InlineData("RunTimeAssembly", null,
        "its target is an assembly known only at run time and its filter is not one sealed attribute type, which would build every matching attribute of every assembly the program has",
        "Filter by the sealed attribute type the code needs, or query typeof(T).Assembly.")]
    [InlineData("RunTimeModule", null,
        "its target is a module known only at run time",
        "Query typeof(T).Module.")]
    [InlineData("OpenTarget", null,
        "its target is an open generic type",
        "Query a constructed type.")]
    [InlineData("NotAnAttributeFilter", null,
        "its filter is not an attribute type, an interface or object",
        "Filter by an attribute type.")]
    [InlineData("Indirect", null,
        "a delegate or function pointer hides its target and filter from the compile",
        "Call the query directly.")]
    [InlineData("MethodHandle", null,
        "a method handle, as an expression tree or reflection uses it, hides its target and filter from the compile",
        "Call the query directly.")]
    [InlineData("UnsupportedOverload", null,
        "NetWasm answers attribute queries on types, assemblies and modules, and this overload takes another target",
        "Query a type, an assembly or a module.")]
    [InlineData("Unresolved", null,
        "the compile cannot resolve its target and filter",
        "Pass a target and a filter the compile knows.")]
    public void ExplainsEachKindOfFallbackByItsReasonAndItsRemedy(
        string kind, string? detail, string reason, string remedy)
    {
        var explanation = _explainer.Explain(new AttributeQueryFallback(Enum.Parse<AttributeQueryFallbackKind>(kind), detail));

        Assert.Equal(reason, explanation.Reason);
        Assert.Equal(remedy, explanation.Remedy);
    }

    [Fact]
    public void AQueryThatReachesTheRuntimeThrowsPlatformNotSupported()
    {
        var explanation = _explainer.Explain(new AttributeQueryFallback(AttributeQueryFallbackKind.Unresolved));

        Assert.Equal("the query throws PlatformNotSupportedException when reached", explanation.Outcome);
    }

    // A target that answers the query itself is not the runtime's own reflection object: the program's class that does
    // is named.
    [Fact]
    public void AQueryATargetAnswersItselfNamesTheClassThatDoes()
    {
        var explanation = _explainer.Explain(
            new AttributeQueryFallback(AttributeQueryFallbackKind.MemberTarget) { AnsweringType = Owner });

        Assert.Equal(
            "the query throws PlatformNotSupportedException when its target is one of the runtime's own reflection " +
            "objects, not an object that answers it itself, such as the program's Fixtures.Owner",
            explanation.Outcome);
    }

    // A type with no full name, such as an array, is named by its canonical name.
    [Fact]
    public void ATypeWithNoFullNameIsNamedByItsCanonicalName()
    {
        var answering = CliTypeIdentity.SzArray(Owner);

        var explanation = _explainer.Explain(
            new AttributeQueryFallback(AttributeQueryFallbackKind.MemberTarget) { AnsweringType = answering });

        Assert.Null(answering.FullName);
        Assert.EndsWith($"such as the program's {answering.CanonicalName}", explanation.Outcome, StringComparison.Ordinal);
    }
}
