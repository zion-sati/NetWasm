// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IOrdinalLiteralHelperResolver
{
    // The core library's comparison with a literal whose chunks are `chunkBytes` wide (0 for the empty literal):
    // OrdinalLiteral0, 2, 4, 8 or 16 of the type the resolver serves.
    MethodInstanceModel Resolve(int chunkBytes);
}

// Finds the comparisons with a literal on one core library type (System.String for strings, System.MemoryExtensions
// for spans), once each. A core library without one fails the build: the compiler and its core library ship together.
internal sealed class OrdinalLiteralHelperResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    string declaringType) : IOrdinalLiteralHelperResolver
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances =
        methodInstances ?? throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly string _declaringType = declaringType ?? throw new ArgumentNullException(nameof(declaringType));
    private readonly ConcurrentDictionary<int, MethodInstanceModel> _helpers = new();

    public MethodInstanceModel Resolve(int chunkBytes) => _helpers.GetOrAdd(chunkBytes, Find);

    private MethodInstanceModel Find(int chunkBytes)
    {
        var name = $"OrdinalLiteral{chunkBytes}";
        var found = _types.FindType(_declaringType, "a string comparison with a literal").Methods.Select(_methods.GetMethod)
            .Where(method => method.IsStatic && method.Name == name).Take(2).ToArray();
        if (found is not [var helper])
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract,
                $"{_declaringType} must define exactly one '{name}'"));
        }
        return _methodInstances.ResolveMethodInstance(helper.Key.Assembly, helper.Key.MetadataToken, _symbols.Format(helper), 0);
    }
}
