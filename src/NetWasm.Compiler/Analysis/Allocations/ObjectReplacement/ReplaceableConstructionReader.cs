// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A constructor that only fills the object.
internal sealed class ReplaceableConstructionReader(
    IReplaceableClassReader classes,
    IConstructorFieldStoreReader constructors) : IReplaceableConstructionReader
{
    private readonly IReplaceableClassReader _classes = classes ?? throw new ArgumentNullException(nameof(classes));
    private readonly IConstructorFieldStoreReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));

    public ReplaceableConstruction? Read(CilInstruction instruction) =>
        _classes.Read(instruction) is { } constructor && _constructors.Read(constructor) is { } stores
            ? new(constructor.DeclaringType, constructor, stores)
            : null;
}
