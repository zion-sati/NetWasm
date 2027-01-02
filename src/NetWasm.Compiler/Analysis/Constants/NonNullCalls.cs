// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The calls that never give null: every method a call's result can come from (Sources) is one no return of which is
// null (NonNullReturnFinder). A value the methods it needs (NonNullValueFlow) all are is a reference that is not null.
internal sealed class NonNullCalls(IReadOnlySet<string> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
{
    private const string ObjectType = "primitive:object";

    private readonly IReadOnlySet<string> _methods = methods ?? throw new System.ArgumentNullException(nameof(methods));
    private readonly IReadOnlyDictionary<string, DispatchCallSiteModel> _sites =
        sites ?? throw new System.ArgumentNullException(nameof(sites));

    // No call is known to give a reference.
    public static NonNullCalls None { get; } =
        new(ImmutableHashSet<string>.Empty, ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

    // The methods, by canonical name, no return of which is null.
    public IReadOnlySet<string> Methods => _methods;

    // The dispatch sites whose targets a virtual call's result comes from, by key.
    public IReadOnlyDictionary<string, DispatchCallSiteModel> Sites => _sites;

    // The same methods with no dispatch site, for a body rewritten since the sites were found, whose offsets they may no
    // longer name: a virtual call's result is then not known.
    internal NonNullCalls WithoutSites() => new(_methods, ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

    // Whether the call at position in the caller's block never gives null.
    internal bool Returns(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position, MethodInstanceModel target) =>
        Sources(caller, block, position, target, _sites) is { } sources && sources.All(_methods.Contains);

    // Whether a call whose result comes from there never gives null.
    internal bool Returns(ReferenceCallSource source) => source.Callee is { } callee
        ? _methods.Contains(callee)
        : !source.Targets.IsDefault && source.Targets.All(target => _methods.Contains(target.Method.CanonicalName));

    // Whether a value that needs these methods to be a reference that is not null is one: null needs one that may be null.
    internal bool Proves(IReadOnlySet<string>? needs) => needs is not null && needs.All(_methods.Contains);

    // Whether the call at position runs its callee: a method that is not virtual, or a virtual one a call names with no
    // constrained prefix (a base call). A constrained call of a static virtual method runs the type argument's own, of
    // which the callee's body is only the default.
    public static bool Direct(ImmutableArray<CilInstruction> block, int position, MethodInstanceModel target) =>
        !target.Definition.IsVirtual || block[position].Operation == CilOperation.Call && !Constrained(block, position);

    // The methods, by canonical name, a call's result can come from: the callee of a direct call (Direct), or every
    // target of a virtual call's dispatch site. Null where those are not all known: a constrained virtual call (a value
    // type's own method, a boxed copy's or a type argument's static one may run), a site the program does not list, a
    // site sharing object's dispatch body or declared on object, whose calls the shared body makes, and a site with no
    // target.
    public static ImmutableArray<string>? Sources(MethodInstanceModel caller, ImmutableArray<CilInstruction> block, int position,
        MethodInstanceModel target, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
    {
        if (Direct(block, position, target)) return [target.CanonicalName];
        if (Constrained(block, position)) return null;
        var targets = Targets(SiteKey(caller, block[position]), sites);
        return targets.IsDefault ? null : [.. targets.Select(static target => target.Method.CanonicalName)];
    }

    internal static string SiteKey(MethodInstanceModel caller, CilInstruction call) => $"{caller.CanonicalName}@{call.Offset:x8}";

    // The targets of a dispatch site, by key, which are all its calls can run: default where they are not (Sources).
    internal static ImmutableArray<DispatchTargetModel> Targets(string site, IReadOnlyDictionary<string, DispatchCallSiteModel> sites) =>
        sites.TryGetValue(site, out var known) && !known.SharesObjectDispatch &&
        known.Declaration.DeclaringType.CanonicalName != ObjectType && !known.Targets.IsEmpty
            ? known.Targets
            : default;

    internal static bool Constrained(ImmutableArray<CilInstruction> block, int position) =>
        position >= 1 && block[position - 1].Operation == CilOperation.Constrained;
}
