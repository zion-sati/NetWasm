// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Values a local holds: a narrow integer once its store truncates it (IFieldLocalStoreBuilder), and a struct whole. The
// fields of a type that places them itself can overlap, and a store to one of those would change another.
internal sealed class ReplaceableFieldClassifier(ITypeRepository types) : IReplaceableFieldClassifier
{
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public bool Classify(AccessedField field) =>
        !field.Type.ContainsGenericParameters &&
        field.Type.StackKind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or
            CliValueKind.NativeInt or CliValueKind.ManagedReference or CliValueKind.ValueType or CliValueKind.V128 &&
        _types.GetTypeDefinition(field.Owner).LayoutKind != CliTypeLayoutKind.Explicit;
}
