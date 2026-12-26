// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// What the compiler knows of the class of an object a reference refers to: exactly the type, or the type or one assignable
// to it. A reference may always be null, which is no object: a constant flow decides that (ConstantValueFlow).
internal readonly record struct TypeFact(CliTypeIdentity Type, bool IsExact);
