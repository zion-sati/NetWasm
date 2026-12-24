// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

public sealed class HostProgramWriterFactory : IHostProgramWriterFactory
{
    private readonly IHostWasiFunctionWriter _wasi;
    private readonly IHostCalleeWriter _callees;

    public HostProgramWriterFactory(IHostWasiFunctionWriter wasi, IHostCalleeWriter callees)
    {
        _wasi = wasi ?? throw new ArgumentNullException(nameof(wasi));
        _callees = callees ?? throw new ArgumentNullException(nameof(callees));
    }

    public IHostProgramWriter Create(HostInteropManifest interop, string helperFolder)
    {
        ArgumentNullException.ThrowIfNull(interop);
        var layout = interop.TargetLayout;
        IHostAddressWriter addresses = layout.ManagedReferenceSize == 8 ? new Wasm64HostAddressWriter() : new Wasm32HostAddressWriter();
        var lowerers = new ScalarHostFunctionLowerer();
        var stores = new ScalarHostStoreFinder();
        var lowerer = new ScalarHostValueLowerer(lowerers);
        var scalars = new ScalarHostValueLifter();
        var arrays = HostNumberArrays.All;
        var lifter = new CompositeHostValueLifter([scalars, new StringHostValueLifter(addresses, layout), new ObjectHostValueLifter(),
            new NumberArrayHostValueLifter(arrays, addresses, layout), new GivenHostValueLifter()]);
        // A nullable crosses as two values into JavaScript and as a record out of an export.
        var returned = new CompositeHostValueLifter([lifter, new NullableHostValueLifter(new ScalarHostReaderFinder(), addresses)]);
        var arguments = new HostArgumentWriter(new CompositeHostArgumentLifter([new ValueHostArgumentLifter(lifter), new CallbackHostArgumentLifter(),
            new NullableHostArgumentLifter(scalars), new MemoryViewHostArgumentLifter(HostMemoryViews.All, addresses, layout)]));
        var results = new CompositeHostResultWriter([new ScalarHostResultWriter(lowerer, stores), new NullableHostResultWriter(lowerers, stores),
            new HandleHostResultWriter(HostHandleTypes.All), new NumberArrayHostResultWriter(arrays, layout)]);
        var settling = new CompositeHostSettlingWriter([new VoidHostSettlingWriter(), new ScalarHostSettlingWriter(lowerers),
            new NullableHostSettlingWriter(lowerers), new HandleHostSettlingWriter(HostHandleTypes.Passing), new ObjectHostSettlingWriter(),
            new NumberArrayHostSettlingWriter(arrays, layout)]);
        var parameters = new CompositeHostParameterWriter([new ScalarHostParameterWriter(lowerer),
            new NullableHostParameterWriter(lowerer), new HandleHostParameterWriter(HostHandleTypes.Passing), new ObjectHostParameterWriter(),
            new NumberArrayHostParameterWriter(arrays, layout)]);
        var frame = new HostExportFrameWriter(parameters, HostCallEntry.Export);
        var callbacks = new HostCallbackWriter(interop.Callbacks,
            new SyncHostExportWriter(new HostExportFrameWriter(parameters, HostCallEntry.Callback), returned));
        var records = new ResultHostAddressWriter(addresses, interop.StatusAbi);
        var lines = new HostStatusLineWriter(interop.StatusAbi);
        return new HostProgramWriter(
            new CommandHostStartWriter(new LibraryHostStartWriter()),
            new HostImportTableWriter(_callees, new CompositeHostImportWriter([
                new DirectHostImportWriter(arguments, lowerer),
                new SubscriptionHostImportWriter(arguments, callbacks, records, lines),
                new PromiseHostImportWriter(arguments, callbacks, records, lines),
                new GivenCallbackHostImportWriter(new CompositeHostImportWriter([
                    new AsyncHostImportWriter(arguments, settling, lines),
                    new StatusHostImportWriter(arguments, results, records, lines)]), arguments, callbacks, interop.StatusAbi)])),
            new HostWasiTableWriter(_wasi),
            new HostExportTableWriter(new CompositeHostExportWriter([
                new SyncHostExportWriter(frame, returned), new AsyncHostExportWriter(frame, returned)])),
            new HostHelperImportWriter(helperFolder));
    }
}
