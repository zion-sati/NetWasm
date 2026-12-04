// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Correctness;

internal sealed class CorpusExportFactory : ICorpusExportFactory
{
    public ImmutableArray<RequestedExport> Create(
            CorpusFixture fixture)
    {
        var exports = ImmutableArray.CreateBuilder<RequestedExport>();
        // A callback-lifted entry is the program's wasi:cli/run, not a requested export. Under the platform world the
        // entry is exported by name, as a reactor's is.
        if ((fixture.RequiresReactor || fixture.PlatformWorld) && !fixture.CallbackEntry)
        {
            exports.Add(new RequestedExport(
                "run",
                fixture.EntryType,
                fixture.WasmEntryMethod));
        }

        if (fixture.ExposesLegacyTrace)
        {
            exports.Add(new("trace", fixture.EntryType, "Trace"));
        }
        if (fixture.UsesTypedTrace)
        {
            exports.Add(new("trace_count", fixture.EntryType, "TraceCount"));
            exports.Add(new("trace_kind", fixture.EntryType, "TraceKind"));
            exports.Add(new("trace_event_id", fixture.EntryType, "TraceEventId"));
            exports.Add(new("trace_payload_low", fixture.EntryType, "TracePayloadLow"));
            exports.Add(new("trace_payload_high", fixture.EntryType, "TracePayloadHigh"));
        }
        return exports.ToImmutable();
    }
}
