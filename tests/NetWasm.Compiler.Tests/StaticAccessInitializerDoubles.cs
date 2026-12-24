// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A static access initializer classifier with one answer for every type.
internal sealed class FixedStaticAccessInitializers(bool runs) : IStaticAccessInitializerClassifier
{
    // Every static access may run its type's initializer, as without preinitialization or knowledge of the type.
    public static FixedStaticAccessInitializers Running { get; } = new(true);

    // No static access runs an initializer.
    public static FixedStaticAccessInitializers Quiet { get; } = new(false);

    public bool MayRunInitializer(EntityKey type) => runs;
}
