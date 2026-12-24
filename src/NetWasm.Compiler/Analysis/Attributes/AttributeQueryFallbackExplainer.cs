// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

// Builder: the reason an attribute query went unanswered, what it does at run time instead, and the remedy.
internal sealed class AttributeQueryFallbackExplainer : IAttributeQueryFallbackExplainer
{
    public AttributeQueryFallbackExplanation Explain(AttributeQueryFallback fallback)
    {
        var (reason, remedy) = Reason(fallback);
        return new(reason, Outcome(fallback), remedy);
    }

    private static string Outcome(AttributeQueryFallback fallback) => fallback.AnsweringType is { } answering
        ? "the query throws PlatformNotSupportedException when its target is one of the runtime's own reflection " +
          $"objects, not an object that answers it itself, such as the program's {AttributeQueryTypeName.Of(answering)}"
        : "the query throws PlatformNotSupportedException when reached";

    private static (string Reason, string Remedy) Reason(AttributeQueryFallback fallback) => fallback.Kind switch
    {
        AttributeQueryFallbackKind.UnbuildableAttribute => (
            $"it may select an attribute NetWasm cannot build: {fallback.Detail}",
            "Filter by the sealed attribute type the code needs, or fix the attribute the reason names."),
        AttributeQueryFallbackKind.UnbuildableRunTimeAttribute => (
            $"an attribute it selects on a type the program has at run time cannot be built: {fallback.Detail}",
            "Fix the attribute the reason names."),
        AttributeQueryFallbackKind.RunTimeFilter => (
            "its filter is not a Type the compile knows",
            "Pass the attribute type with typeof, or use the generic overload."),
        AttributeQueryFallbackKind.EveryAttribute => (
            "its target is a Type known only at run time and its filter takes every attribute, which would build " +
            "every attribute of every type the program has",
            "Filter by the attribute type the code needs."),
        AttributeQueryFallbackKind.MemberTarget => (
            "its target is a member the compile cannot prove to be a Type; NetWasm answers attribute queries on types, " +
            "assemblies and modules",
            "Query the Type itself."),
        AttributeQueryFallbackKind.ProviderTarget => (
            "its target is an ICustomAttributeProvider the compile cannot prove to be a Type, an assembly or a module",
            "Query the Type, assembly or module itself."),
        AttributeQueryFallbackKind.RunTimeAssembly when fallback.Detail is { } detail => (
            $"its target is an assembly known only at run time and {detail}",
            "Query typeof(T).Assembly or Assembly.GetExecutingAssembly()."),
        AttributeQueryFallbackKind.RunTimeAssembly => (
            "its target is an assembly known only at run time and its filter is not one sealed attribute type, which " +
            "would build every matching attribute of every assembly the program has",
            "Filter by the sealed attribute type the code needs, or query typeof(T).Assembly."),
        AttributeQueryFallbackKind.RunTimeModule => (
            "its target is a module known only at run time",
            "Query typeof(T).Module."),
        AttributeQueryFallbackKind.OpenTarget => (
            "its target is an open generic type",
            "Query a constructed type."),
        AttributeQueryFallbackKind.NotAnAttributeFilter => (
            "its filter is not an attribute type, an interface or object",
            "Filter by an attribute type."),
        AttributeQueryFallbackKind.Indirect => (
            "a delegate or function pointer hides its target and filter from the compile",
            "Call the query directly."),
        AttributeQueryFallbackKind.MethodHandle => (
            "a method handle, as an expression tree or reflection uses it, hides its target and filter from the compile",
            "Call the query directly."),
        AttributeQueryFallbackKind.UnsupportedOverload => (
            "NetWasm answers attribute queries on types, assemblies and modules, and this overload takes another target",
            "Query a type, an assembly or a module."),
        _ => (
            "the compile cannot resolve its target and filter",
            "Pass a target and a filter the compile knows."),
    };
}
