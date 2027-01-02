// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class MethodDeclarationDetector(IMethodRepository methods) : IMethodDeclarationDetector
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public bool Detect(ImmutableArray<TypeDefinitionModel> types, IReadOnlySet<string> owners, IReadOnlySet<string> names)
    {
        ArgumentNullException.ThrowIfNull(owners);
        ArgumentNullException.ThrowIfNull(names);
        return types.Any(type => owners.Contains(type.FullName) &&
            type.Methods.Any(method => names.Contains(_methods.GetMethod(method).Name)));
    }
}
