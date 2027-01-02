// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The constructor runs in the middle of a running program, at the first access to one of the type's fields. So a store into
/// a field the program has would undo its value, and the code before a store, which computes the field's value, may have no
/// effect that depends on when it runs.
/// </summary>
internal sealed class InitialValueObstacleFinder(IEnumerable<IInitialValueEffectFinder> effects) : IInitialValueObstacleFinder
{
    private readonly IInitialValueEffectFinder[] _effects = [.. effects ?? throw new ArgumentNullException(nameof(effects))];

    public string? Find(InitialValueCode constructor, InitialValueScope scope)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        ArgumentNullException.ThrowIfNull(scope);
        string? effect = null;
        for (var index = 0; index < constructor.Instructions.Length; index++)
        {
            var instruction = constructor.Instructions[index];
            effect ??= _effects.Select(finder => finder.Find(constructor, index, scope)).FirstOrDefault(static found => found is not null);
            if (instruction.Operation != CilOperation.StoreStaticField) continue;
            var field = scope.Metadata.Fields.GetField(CilOperands.FieldKey(instruction.Operand));
            var name = $"{scope.Metadata.Symbols.Format(field.DeclaringType)}.{field.Name}";
            if (!scope.New.Contains(field.Key)) return $"{name} has an initial value now, and the app has the field already";
            if (effect is not null) return $"the initial value of {name} {effect}";
        }
        return null;
    }
}
