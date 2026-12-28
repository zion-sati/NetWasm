// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IRetypedReferenceClassifier
{
    // Whether a reference declared as the type may hold an object that is none of it: one stored through another field at the
    // address of the field it comes from (LayoutKind.Explicit).
    bool MayHoldAnother(CliTypeIdentity declared);
}
