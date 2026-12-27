// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The keys that go with the plans a compile was made with.</summary>
internal sealed class HeldTypeRelationshipKeyCacheProvider(ServedPlans served) : ITypeRelationshipKeyCacheProvider
{
    private readonly ServedPlans _served = served ?? throw new ArgumentNullException(nameof(served));

    public TypeRelationshipKeyCache Get() => _served.Keys;
}
