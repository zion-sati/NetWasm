// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A field with data of the assembly's behind it needs that too. A static constructor that the program lacks comes with the edit
// (MissingInitializerFinder).
internal sealed class AppendableStaticFieldClassifier : IAppendableStaticFieldClassifier
{
    public bool IsAppendable(FieldDefinitionModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field is { IsStatic: true, InitialData.IsDefaultOrEmpty: true };
    }
}
