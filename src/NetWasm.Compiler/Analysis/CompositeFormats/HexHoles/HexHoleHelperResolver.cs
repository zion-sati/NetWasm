// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

internal sealed class HexHoleHelperResolver(
    ITypeFinder types,
    IMethodRepository methods,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols) : IHexHoleHelperResolver
{
    private const string HelperType = "System.Text.InterpolatedHexHoles";

    private readonly ITypeFinder _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ??
        throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolver _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly ISymbolFormatter _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));
    private readonly ConcurrentDictionary<string, MethodDefinitionModel> _helpers = new(StringComparer.Ordinal);

    public MethodInstanceModel Resolve(IntegerHole hole)
    {
        var names = InterpolatedHandlers.Helpers[hole.Method.DeclaringType.FullName!];
        var name = hole.Parameters == 3 ? names.Aligned : names.Plain;
        var helper = _helpers.GetOrAdd(name, name => _types.FindType(HelperType, "a hexadecimal number in a formatted string").Methods
            .Select(_methods.GetMethod)
            .ContractMember(method => method.Name == name, HelperType, name));
        return _methodInstances.ResolveMethodInstance(
            helper.Key.Assembly,
            helper.Key.MetadataToken,
            _symbols.Format(helper),
            0,
            new CliGenericContext([], [hole.Method.MethodArguments[0]]));
    }
}
