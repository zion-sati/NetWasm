// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public interface IHostExportFrameWriter
{
    /// <summary>
    /// Writes an export's function: it starts the call, lowers the arguments, runs the form's body and releases what
    /// the program does not own.
    /// </summary>
    HostExpression Write(HostInteropExport exported, HostExportForm form);
}

/// <param name="Head">The function's start, up to its body.</param>
/// <param name="Prologue">Statements before the call starts, or nothing.</param>
/// <param name="ArgumentCount">The expression that counts the arguments the caller gave.</param>
/// <param name="Guard">Statements before the arguments are lowered, or nothing.</param>
/// <param name="Body">The statement that calls the program, given the call's expression.</param>
/// <param name="Fail">The statement that gives the caller the error of a failed call, given the error's expression.</param>
public sealed record HostExportForm(string Head, string Prologue, string ArgumentCount, string Guard,
    Func<string, HostExpression> Body, Func<string, string> Fail);
