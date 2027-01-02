// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendableMethodClassifier
{
    // Whether a method the program never reached needs nothing but its code compiled into a function of its own.
    bool IsAppendable(MethodDefinitionModel method, MethodInstanceModel? constructed, ProgramMetadataServices metadata);
}
