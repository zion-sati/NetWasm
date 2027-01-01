// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// The shared body (CoreLib's SharedObjectDispatch) for a virtual call of a declaration that the namer names one for; null
// for any other.
internal interface ISharedObjectDispatchResolver
{
    MethodInstanceModel? Resolve(MethodInstanceModel declaration);
}

internal sealed class SharedObjectDispatchResolver(
    ISharedDispatchBodyNamer names,
    ITypeFinder typeFinder,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : ISharedObjectDispatchResolver
{
    private const string HelperType = "System.Runtime.CompilerServices.SharedObjectDispatch";

    private readonly ISharedDispatchBodyNamer _names = names ?? throw new ArgumentNullException(nameof(names));
    private readonly ITypeFinder _typeFinder = typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));

    public MethodInstanceModel? Resolve(MethodInstanceModel declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var helperName = _names.Name(declaration);
        if (helperName is null)
        {
            return null;
        }
        var candidates = _typeFinder.FindType(HelperType, "a call to a method that any object may answer").Methods
            .Select(_methods.GetMethod)
            .Where(static method => method.IsStatic)
            .Where(method => method.Name == helperName)
            .Take(2)
            .ToArray();
        if (candidates.Length != 1)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.RuntimeContract,
                $"shared object dispatch must define exactly one '{helperName}'"));
        }
        var helper = candidates[0];
        return _methodInstances.ResolveMethodInstance(
            helper.Key.Assembly, helper.Key.MetadataToken, _symbols.Format(helper), 0);
    }
}
