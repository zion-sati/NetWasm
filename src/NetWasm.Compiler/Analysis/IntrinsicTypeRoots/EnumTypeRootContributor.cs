// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

// The intrinsics that take an enum as a Type may be passed any enum the program reaches: Enum.ToObject boxes it, and
// Enum.GetValues makes an array of it or of its underlying type.
internal sealed class EnumTypeRootContributor(IEnumDefinitionReader enums, IArrayTypeRootAdder arrays) : IIntrinsicRootContributor
{
    private readonly IEnumDefinitionReader _enums = enums ?? throw new ArgumentNullException(nameof(enums));
    private readonly IArrayTypeRootAdder _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));

    public void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(roots);
        var demands = sources.Demands;
        if (!demands.TypeBasedEnumValues && !demands.BoxEnums) return;
        foreach (var type in sources.Types)
        {
            if (_enums.Read(type) is not { } definition) continue;
            if (type.Shape == CliTypeShape.GenericInstantiation || definition.GenericArity == 0)
            {
                if (demands.BoxEnums)
                {
                    roots.RuntimeTypes.Add(type);
                    roots.AllocatedTypes.Add(type);
                }
                if (demands.TypeBasedEnumValues)
                {
                    _arrays.Add(type, demands, roots);
                }
            }
            // An open enum definition still exposes its concrete underlying
            // array, although it cannot supply enum instance storage.
            if (demands.TypeBasedEnumValues)
            {
                _arrays.Add(definition.EnumUnderlyingType, demands, roots);
            }
        }
    }
}
