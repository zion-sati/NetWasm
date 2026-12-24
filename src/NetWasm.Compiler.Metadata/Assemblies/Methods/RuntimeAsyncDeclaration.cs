// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Whether a method compiles as runtime async, and from what: Body, the method beside it that can run its lowered body;
// StateMachineMoveNext, the MoveNext its body is rewritten from; IteratorMember, the async iterator's member it is.
internal readonly record struct RuntimeAsyncDeclaration(bool IsRuntimeAsync, EntityKey? Body, EntityKey? StateMachineMoveNext,
    AsyncIteratorMember? IteratorMember);
