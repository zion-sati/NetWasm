// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstructorBuiltClassClassifier
{
    // Whether the type is a class whose objects only its IL constructors build: neither the compiler, nor the runtime, nor
    // native code makes or fills one.
    bool Classify(EntityKey type);
}
