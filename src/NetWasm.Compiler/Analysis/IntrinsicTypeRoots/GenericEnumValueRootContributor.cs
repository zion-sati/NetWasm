// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// Enum.GetValues<TEnum> and GetValuesAsUnderlyingType<TEnum> return an array of the one enum they name.
internal sealed class GenericEnumValueRootContributor(IEnumDefinitionReader enums, IArrayTypeRootAdder arrays) : IIntrinsicRootContributor
{
    private readonly IEnumDefinitionReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IArrayTypeRootAdder _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        foreach (var method in sources.EnumValues.Where(method => !method.MethodArguments.IsEmpty))
        {
            if (method.MethodArguments.Length != 1 ||
                _enums.Read(method.MethodArguments[0]) is not { } definition ||
                method.MethodArguments[0].Shape == CliTypeShape.Named && definition.GenericArity != 0)
            {
                throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.RuntimeContract,
                    "Enum array construction requires one closed enum type argument.", method.CanonicalName));
            }
            _arrays.Add(
                method.Definition.Name == "InternalGetValuesAsUnderlyingType"
                    ? definition.EnumUnderlyingType
                    : method.MethodArguments[0],
                sources.Demands,
                roots);
        }
    }
}
