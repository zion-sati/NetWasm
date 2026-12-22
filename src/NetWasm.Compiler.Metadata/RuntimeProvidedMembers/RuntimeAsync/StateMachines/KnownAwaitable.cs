// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// An awaitable of a type the runtime awaits itself, and the position where the await of it starts: its GetAwaiter call,
// or the store of the temporary a struct goes through.
internal readonly record struct KnownAwaitable(int First, CliTypeIdentity Type);
