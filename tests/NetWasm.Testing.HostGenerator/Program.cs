// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;
using NetWasm.Testing.HostGenerator;

if (args.Length != 4)
{
    Console.Error.WriteLine("usage: NetWasm.Testing.HostGenerator <module.wasm> <interop.json> <hosting JavaScript folder> <program.mjs>");
    return 2;
}

var interop = JsonSerializer.Deserialize<HostInteropManifest>(
    File.ReadAllText(args[1]), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
    ?? throw new InvalidOperationException($"{args[1]} is empty.");
var callees = new CompositeHostCalleeWriter(
    [new ModuleHostCalleeWriter(), new ServiceHostCalleeWriter(HostServices.All), new GlobalHostCalleeWriter()]);
var wasi = new AdapterWasiFunctionWriter(new HostWasiFunctionWriter());
var writer = new LinkedModuleHostWriter(
    new WasmFunctionImportReader(),
    new FirstUnsupportedHostFeatureFinder([
        new UnsupportedInteropTypeFinder(), new UnsupportedHostServiceFinder(callees), new UnsupportedModuleImportFinder(wasi),
    ]),
    new HostProgramWriterFactory(wasi, callees));
File.WriteAllText(args[3], writer.Write(File.ReadAllBytes(args[0]), interop, args[2]));
return 0;
