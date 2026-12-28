// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The types given: references of those may hold an object that is none of them.
internal sealed class RetypedReferences(params CliTypeIdentity[] types) : IRetypedReferenceClassifier
{
    public bool MayHoldAnother(CliTypeIdentity declared) => types.Contains(declared);
}
