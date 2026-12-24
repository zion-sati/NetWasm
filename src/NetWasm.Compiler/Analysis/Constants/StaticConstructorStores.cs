// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// What a static constructor stores in its own type's static fields: the constants it stores before anything else
// runs, less any field it stores or addresses again; the fields every store of which stores zero; and whether those
// leading stores are all it does. No constructor stores nothing and is complete.
internal sealed record StaticConstructorStores(
    IReadOnlyDictionary<EntityKey, StoredConstant> Constants,
    IReadOnlySet<EntityKey> ZeroFields,
    bool Complete);

// A constant as the evaluation stack holds it: a number, null, or a string literal (a reference to the one object
// every ldstr of that text pushes).
internal readonly record struct StoredConstant(CliValueKind Kind, long Integer, double Real, string? Literal = null);
