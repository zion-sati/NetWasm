// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>Writes what the program calls of its host, and what of it the host calls.</summary>
internal sealed class KeptInteropWriter : IKeptProgramPartWriter
{
    public void Write(ReachableProgram program, KeptProgramWriter writer)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(writer);
        writer.Many(program.JSImportMethods, method => writer.Entity(method.Key));
        writer.Many(program.WitImportMethods, method => writer.Entity(method.Key));
        writer.Values(program.NativeCallbacks, writer.Method);
        writer.Many(program.HostCallbacks, callback =>
        {
            writer.Entity(callback.ImportMethod);
            writer.Int(callback.ParameterIndex);
            writer.Method(callback.Invoke);
        });
        writer.Values(program.JavaScriptAsyncBindings, binding => Write(binding, writer));
        writer.Pairs(program.JavaScriptConversions, writer.String, writer.Method);
        writer.Bool(program.ProducesJavaScriptErrors);
    }

    private static void Write(JavaScriptAsyncMethodBinding binding, KeptProgramWriter writer)
    {
        writer.Entity(binding.Method);
        writer.Int((int)binding.Return.Kind);
        writer.Type(binding.Return.ResultType);
        writer.Type(binding.TaskType);
        writer.Method(binding.SetResult);
        writer.Method(binding.SetException);
        writer.Method(binding.SetCanceled);
        writer.Optional(binding.ValueTaskTaskField, writer.Field);
        writer.Optional(binding.ValueTaskAsTask, writer.Method);
        writer.Field(binding.StatusField);
        writer.Optional(binding.ResultField, writer.Field);
        writer.Optional(binding.GetVoidResult, writer.Method);
        writer.Optional(binding.NotifyCompletion, writer.Method);
        writer.Optional(binding.CommandEntry, entry =>
        {
            writer.Method(entry.Start);
            writer.Method(entry.Callback);
            writer.Method(entry.ExitCode);
        });
    }
}
