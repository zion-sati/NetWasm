// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

internal interface IReturnedArgumentClassifier
{
    // Whether the body, under the project's feature switches, only returns its method's first argument.
    bool Classify(CilMethodBody body);
}
