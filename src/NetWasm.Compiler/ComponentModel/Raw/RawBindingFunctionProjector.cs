// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed class RawBindingFunctionProjector(IWitTypeIdentityFormatter types) : IRawBindingFunctionProjector
{
    private readonly IWitTypeIdentityFormatter _types = types ??
        throw new ArgumentNullException(nameof(types));

    public ImmutableArray<WitInterfaceFunction> Project(RawValidatedBindingPlan plan)
    {
        var document = plan.Plan.Selection.Catalog.Document;
        return
        [
            .. plan.Plan.Imports
                .OfType<RawWitImportLayout.Callable>()
                .Select(import => Project(document, plan, import)),
        ];
    }

    private WitInterfaceFunction Project(
        WitDocument document,
        RawValidatedBindingPlan validated,
        RawWitImportLayout.Callable import)
    {
        if (!validated.Plan.Selection.Catalog.Imports.TryGetValue(
                import.Identity,
                out var candidate)
            || candidate is not RawWitImportDeclaration.Callable declaration
            || !ReferenceEquals(declaration.Definition, import.Function.Declaration)
            || string.IsNullOrWhiteSpace(declaration.DeploymentInterfaceName))
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.ComponentContract,
                "deployment imports must retain their selected versioned WIT identity"));
        }

        return new(
            declaration.DeploymentInterfaceName,
            import.Function.Declaration.Name,
            [.. import.Function.Declaration.Parameters.Select(parameter =>
                _types.Format(document, parameter.Type))],
            import.Function.Declaration.Result is null
                ? []
                : [_types.Format(document, import.Function.Declaration.Result)]);
    }
}
