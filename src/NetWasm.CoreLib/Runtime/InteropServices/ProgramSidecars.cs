// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices
{
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices.Sidecars;

    // NetWasm: a program's sidecars, files beside it that its host mounts under /netwasm-sidecars by their names
    // (issue 225): type-symbols, method-symbols and time zone data.
    internal static unsafe class ProgramSidecars
    {
        // The runtime initializer stores the compiler's sidecar descriptor here; zero when nothing that reads it
        // is in the program. No initializer: a static constructor would run on first use and clear it.
#pragma warning disable CS0649
        internal static nint s_descriptor;
#pragma warning restore CS0649

        private static bool s_typeSymbolsLoaded;

        // NetWasmTypeNames, which the compiler folds: a program built without names carries no loader, even one
        // that reads names, which then read type#<id>.
        internal const string TypeNamesSwitch = "NetWasm.Runtime.TypeNames";

        [FeatureSwitchDefinition(TypeNamesSwitch)]
        private static bool TypeNamesSupported => AppContext.TryGetSwitch(TypeNamesSwitch, out var supported) && supported;

        internal static SidecarDescriptor? Descriptor =>
            s_descriptor == 0 ? null : SidecarDescriptor.Read((byte*)s_descriptor);

        // The name of this program's sidecar with that suffix (App.wasm.tz-info); none without a descriptor.
        internal static string? FileName(string suffix) =>
            Descriptor is { } descriptor ? descriptor.ProgramFileName + suffix : null;

        // The startup preflights the compiler places, each with its own switch so a program pays only for the
        // files it loads: type-symbols with NetWasmTypeNames, method-symbols with NetWasmManagedStackTrace. Neither
        // fails the program. Reading a file waits on wasi:filesystem through the Component Model's event loop, so
        // only a program whose world has one loads them; the host of any other registers method symbols with the
        // runtime itself.
        //
        // Type names are read through TypeSymbols, which calls LoadTypeSymbols first: the loader is in a program,
        // and its preflight placed, only when something reads a name. The preflight has already run by then, so
        // that call returns at once. It stays a method of its own, never inlined into a reader, because the compiler
        // places the preflight, and decides whether the program reads names, by finding it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void LoadTypeSymbols()
        {
            if (!TypeNamesSupported || s_typeSymbolsLoaded)
            {
                return;
            }
            s_typeSymbolsLoaded = true;
            if (!PlatformWorld.ProvidesWasi() || !PlatformWorld.ImportsEventLoop())
            {
                return;
            }
            if (Descriptor is { LoadsTypeSymbols: true } descriptor)
            {
                WasiPlatformServicesComposition.CreateTypeSymbolLoader().Load(descriptor);
            }
        }

        // A hot-reload build's patch calls this with the names of the types an edit adds, in the format of the type-symbols
        // file. The compiler keeps it in no other program. One whose host mounted no file reads type#<id> of them all.
        internal static void AddTypeSymbols(nint file, int length)
        {
            SharedArrays.ForgetReplacedTypes();
            System.Reflection.RuntimeAssembly.MakeRoomForAdded();
            LoadTypeSymbols();
            if (TypeSymbols.Installed is { } installed)
            {
                TypeSymbols.Install(new SymbolSidecarMerger().Merge(installed, new ReadOnlySpan<byte>((void*)file, length)));
            }
        }

        internal static void LoadMethodSymbols()
        {
            if (!PlatformWorld.ProvidesWasi() || !PlatformWorld.ImportsEventLoop())
            {
                return;
            }
            if (Descriptor is { LoadsMethodSymbols: true } descriptor)
            {
                WasiPlatformServicesComposition.CreateMethodSymbolLoader().Load(descriptor);
            }
        }

        [MethodImpl(MethodImplOptions.InternalCall)]
        internal static extern void RegisterMethodSymbol(int id, char* characters, int length);
    }
}
