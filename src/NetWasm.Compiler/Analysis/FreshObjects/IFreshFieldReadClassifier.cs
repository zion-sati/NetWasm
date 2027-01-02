// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IFreshFieldReadClassifier
{
    // Whether the body reads a field that an object it makes and that can be followed has.
    bool Classify(CilMethodBody body);
}
