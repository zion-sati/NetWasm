// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal sealed class RecursionExceptionResolver(
    ITypeFinder typeFinder,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IRecursionExceptionResolver
{
    private readonly ITypeFinder _typeFinder =
        typeFinder ?? throw new ArgumentNullException(nameof(typeFinder));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    // TypeLoadException(string), which the replacement body throws, as Native AOT's code does where it stops the growth.
    public MethodInstanceModel Resolve()
    {
        // ".ctor" names only instance constructors; the type initializer is ".cctor".
        var constructor = _typeFinder.FindType("System.TypeLoadException", "a generic type that expands without end").Methods
            .Select(_methods.GetMethod)
            .Where(static method => method.Name == ".ctor")
            .ContractMember(static method => method.Signature.ParameterTypes.AsSpan().SequenceEqual([CliValueKind.ManagedReference]),
                "System.TypeLoadException", ".ctor", "taking a message");
        return _methodInstances.ResolveMethodInstance(
            constructor.Key.Assembly, constructor.Key.MetadataToken, _symbols.Format(constructor), 0);
    }
}
