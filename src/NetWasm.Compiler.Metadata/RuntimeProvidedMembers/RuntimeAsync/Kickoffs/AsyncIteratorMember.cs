// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// A member of an async iterator's machine that compiles as runtime async: MoveNextAsync (Dispose false) or DisposeAsync,
// with the machine, its MoveNext and its MoveNextAsync.
internal readonly record struct AsyncIteratorMember(TypeDefinitionHandle Machine, MethodDefinitionHandle MoveNext,
    MethodDefinitionHandle MoveNextAsync, bool Dispose);
