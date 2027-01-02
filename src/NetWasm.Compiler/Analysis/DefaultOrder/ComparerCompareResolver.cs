// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

internal interface IComparerCompareResolver
{
    // The method a call of IComparer<element>.Compare on an object of exactly the comparer type runs, or null where
    // the type does not implement it with a method of its own IL.
    MethodInstanceModel? Resolve(CliTypeIdentity comparer, CliTypeIdentity element);
}

// Dispatches the interface method as a call through the interface would, so an explicit implementation and an
// inherited one are found as at run time.
internal sealed class ComparerCompareResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IDispatchTargetResolver dispatchTargets) : IComparerCompareResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IDispatchTargetResolver _dispatchTargets = dispatchTargets ?? throw new ArgumentNullException(nameof(dispatchTargets));

    public MethodInstanceModel? Resolve(CliTypeIdentity comparer, CliTypeIdentity element)
    {
        ArgumentNullException.ThrowIfNull(comparer);
        ArgumentNullException.ThrowIfNull(element);
        var definition = _types.FindType("System.Collections.Generic.IComparer`1", "a comparison through Comparer<T>.Default");
        var compare = definition.Methods.Select(_methods.GetMethod)
            .ContractMember(static method => method.Name == "Compare", definition.FullName, "Compare");
        var declaration = new MethodInstanceModel(
            compare,
            CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(definition), [element]),
            [],
            compare.Signature.Substitute([element]));
        return _dispatchTargets.Resolve(declaration, comparer)?.Method is { Definition.HasManagedBody: true } implementation
            ? implementation
            : null;
    }
}
