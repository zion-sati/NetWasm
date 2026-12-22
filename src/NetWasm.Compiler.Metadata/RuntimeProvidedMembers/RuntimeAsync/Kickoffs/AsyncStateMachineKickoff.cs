// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Kickoffs;

// A method Roslyn compiled to an async state machine: the machine type and its MoveNext.
internal readonly record struct AsyncStateMachineKickoff(TypeDefinitionHandle Machine, MethodDefinitionHandle MoveNext);
