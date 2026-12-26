// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.Snapshots;

// Before wasm-opt, which then removes the setup code that nothing calls any more and lays out the final module. The
// evaluator has no host: setup that calls an import stops it, and a module whose setup did not run to its end is never
// shipped, as an instance would resume from a half-made runtime.
public sealed class StartupSnapshotEvaluator(
    IBinaryenToolRunner tools,
    IByteFileReader reader,
    IByteFileWriter writer,
    IWasmFunctionExportFinder exports,
    IWasmInitialMemoryEnlarger memories,
    IStartupSnapshotFailureReader failures) : IStartupSnapshotEvaluator
{
    // 1 MiB, doubled at each try.
    private const uint FirstExtraPages = 16;

    private readonly IBinaryenToolRunner _tools = tools ?? throw new ArgumentNullException(nameof(tools));
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IWasmFunctionExportFinder _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    private readonly IWasmInitialMemoryEnlarger _memories = memories ?? throw new ArgumentNullException(nameof(memories));
    private readonly IStartupSnapshotFailureReader _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    public void Evaluate(string modulePath, ComponentTarget target, bool keepNames, bool relaxedSimd)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        ArgumentNullException.ThrowIfNull(target);
        var setup = CanonicalAbiNames.StartupSnapshot(target.Width == "wasm64" ? WasmTarget.Wasm64 : WasmTarget.Wasm32);
        var module = _reader.Read(modulePath);
        if (!_exports.Finds(module, setup))
        {
            return;
        }

        var arguments = Arguments(modulePath, setup, target, keepNames, relaxedSimd);
        for (var extraPages = FirstExtraPages; ; extraPages *= 2)
        {
            var result = _tools.Run(BinaryenToolIds.WasmCtorEval, arguments);
            if (result.ExitCode != 0)
            {
                throw ComponentException.Tool("wasm-ctor-eval failed to make the startup snapshot: " + result.FailureDescription);
            }
            // The evaluator drops the export once setup has run to its end; it reports success either way.
            if (!_exports.Finds(_reader.Read(modulePath), setup))
            {
                return;
            }
            var failure = _failures.Read(result);
            if (!failure.NeedsMemory || _memories.Enlarge(module, extraPages) is not { } enlarged)
            {
                throw ComponentException.Invalid(
                    $"runtime setup could not run while building, so the module has no startup snapshot ({failure.Reason}). " +
                    "Code that runs before Main, such as a C or C++ static constructor, must not use the host. " +
                    "Set NetWasmStartupSnapshot to Disabled to run setup in each instance.");
            }
            _writer.Write(modulePath, enlarged);
        }
    }

    private static ImmutableArray<string> Arguments(
        string modulePath, string setup, ComponentTarget target, bool keepNames, bool relaxedSimd)
    {
        // The same features the merge and wasm-opt allow.
        var arguments = ImmutableArray.CreateBuilder<string>();
        arguments.AddRange(
            modulePath,
            "--ctors=" + setup,
            "--enable-multimemory",
            "--enable-exception-handling",
            "--enable-reference-types",
            "--enable-multivalue",
            "--enable-bulk-memory",
            "--enable-nontrapping-float-to-int",
            "--enable-simd");
        if (relaxedSimd)
        {
            arguments.Add("--enable-relaxed-simd");
        }
        if (target.Width == "wasm64")
        {
            arguments.Add("--enable-memory64");
        }
        if (keepNames)
        {
            arguments.Add("--debuginfo");
        }
        arguments.Add("--output");
        arguments.Add(modulePath);
        return arguments.ToImmutable();
    }
}
