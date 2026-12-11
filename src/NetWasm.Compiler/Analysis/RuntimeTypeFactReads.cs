// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

// The type facts a program reads at run time, which decide the types those reads can return beyond base types, which
// any read takes: generic arguments, declaring types, generic definitions, element types, interfaces and each Nullable<T>'s T.
internal readonly record struct RuntimeTypeFactReads(
    bool GenericArguments = false,
    bool DeclaringTypes = false,
    bool GenericDefinitions = false,
    bool ElementTypes = false,
    bool Interfaces = false,
    bool NullableUnderlyingTypes = false);
