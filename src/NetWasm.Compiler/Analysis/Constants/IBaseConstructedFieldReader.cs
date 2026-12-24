// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IBaseConstructedFieldReader
{
    // Of the fields, those the called base constructor's type or a base type of it declares: what the call sets. A type
    // between the calling constructor's and that one had its constructor inlined, so its fields are the caller's to set.
    IEnumerable<EntityKey> Read(MethodInstanceModel baseConstructor, IEnumerable<EntityKey> fields);
}
