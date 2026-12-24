// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// An await's code in MoveNext: from its state store (Start, after the IsCompleted test) to the end of its resumption
// (ResumeEnd), the local of its awaiter, and the load of the awaiter GetResult is called on (at ResumeEnd, or after the
// machine's address there when the result goes to one of its fields).
internal readonly record struct AwaitSuspension(int Start, int Awaiter, int ResumeEnd, int GetResult);
