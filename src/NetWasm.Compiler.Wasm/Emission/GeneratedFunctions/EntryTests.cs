// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// The runtime function that tells whether the program's start is still to come, and which of its answers says so.
internal readonly record struct EntryStartTest(int FunctionIndex, bool StartsWhen);

// What an entry the host calls again and again asks in its own code before it calls the runtime. Start is null where
// only the start itself can tell what is left to do, and FinalizersWaitingFunctionIndex where no type has a finalizer.
internal sealed record EntryTests(EntryStartTest? Start, int? FinalizersWaitingFunctionIndex);
