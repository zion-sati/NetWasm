// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Wit.Bindings.Cancellation;

// The C# expressions generated code lowers a value with: whether it leaves through an export, and what keeps the handles it
// passes, or null when nothing does.
internal sealed record WitLoweringScope(string Exports, string? Sent)
{
    // The arguments of a call that hands over a handle.
    public string Transfer(string argument) => Sent is null ? argument : $"{argument}, {Sent}";

    // The arguments of a type's lowering function after the value. Only a type that passes handles takes the second.
    public string Arguments(bool sendsHandles) => sendsHandles ? Transfer(Exports) : Exports;

    // The matching parameters.
    public static string Parameters(bool sendsHandles) =>
        sendsHandles ? "bool exportBoundary, WitSentHandles? sent = null" : "bool exportBoundary";
}
