// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// An enum declares no methods: System.Enum implements them for it, its interface methods explicitly (ISpanFormattable.TryFormat,
// IConvertible's), which System.Enum's method implementations map as the enum's own would (ECMA-335 II.12.2).
internal sealed class EnumImplementationTargetFinder(ITypeFinder types, IMethodImplementationFinder implementations) : IConstrainedTargetFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodImplementationFinder _implementations =
        implementations ?? throw new ArgumentNullException(nameof(implementations));

    public ImmutableArray<MethodDefinitionModel> Find(ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.ConcreteType.IsEnum)
        {
            return [];
        }
        var enumType = _types.FindType("System.Enum", "a method called on an enum");
        return _implementations.Find(CliTypeIdentity.Named(enumType.Key.Assembly, enumType.Namespace, enumType.Name, false), request);
    }
}
