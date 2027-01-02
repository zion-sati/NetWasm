// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Composes the generator with everything a generated host serves.</summary>
public static class HostProgramGeneratorFactory
{
    public static IHostProgramGenerator Create()
    {
        var served = ServedWasiFunctions.All;
        var callees = new CompositeHostCalleeWriter(
            [new ModuleHostCalleeWriter(), new ServiceHostCalleeWriter(HostServices.All), new GlobalHostCalleeWriter()]);
        var servedCallees = new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedFunction);
        var requests = new HttpWasiFunctionWriter(new FileSystemWasiFunctionWriter(
            FileSystemWasiFunctions.BuiltIn, new BuiltInFilesFinder(), new NoSocketsWasiFunctionWriter(new HostWasiFunctionWriter())));
        // What the app serves comes first, and of that the calls on its streams, files and requests: the writer after them
        // has only the functions the app itself has.
        var wasi = new AdapterWasiFunctionWriter(new ServedWasiStreamWriter(ServedWasiStreams.Calls, new FileSystemWasiFunctionWriter(
            FileSystemWasiFunctions.Served, new ServedFilesFinder(servedCallees),
            new ServedHttpWasiFunctionWriter(
                servedCallees, new ServedFunctionCalleeWriter(ServedFunctionCalleeWriter.SuppliedClass), requests,
                new ServedWasiFunctionWriter(served, servedCallees, new WaitingWasiFunctionWriter(requests))))));
        return new HostProgramGenerator(
            new FirstUnsupportedHostFeatureFinder([
                new UnservableInterfaceFinder([
                    .. served.Keys, FileSystemWasiFunctions.Preopens, ServedHttpWasiFunctionWriter.Client, ServedHttpWasiFunctionWriter.Types,
                ]),
                new IncompleteServedGroupFinder(ServedHttpWasiFunctionWriter.Types, ServedHttpWasiFunctionWriter.Client),
                new UnsupportedInteropTypeFinder(),
                new UnsupportedHostServiceFinder(callees),
                new UnsupportedModuleImportFinder(wasi),
                new UngrantedCapabilityFinder(),
            ]),
            new HostProgramWriterFactory(wasi, callees));
    }
}
