// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Whether an access to a static field of the type may run the type's initializer there: whether the emitted code
// checks that initializer at the access.
internal interface IStaticAccessInitializerClassifier
{
    bool MayRunInitializer(EntityKey type);
}
