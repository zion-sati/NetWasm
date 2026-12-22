// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstructorFieldAccessRecorder
{
    // Records an access of a field: a store sets it from here on, and a load before that reads what no store put there,
    // which fails it. A field the walk does not follow changes nothing.
    void Record(EntityKey field, bool isStore, ConstructorBlockState state);
}
