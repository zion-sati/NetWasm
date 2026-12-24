// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Layout;

// Builds the static data that holds preinitialized types' starting values.
internal interface IPreinitializedStaticDataBuilder
{
    void Build();
}
