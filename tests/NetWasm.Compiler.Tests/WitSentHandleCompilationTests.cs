// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A canceled call gives back every handle among its arguments if its callee never took them, wherever a type nests them.
// One whose callee had taken them drops nothing: they are the callee's.
public sealed class WitSentHandleCompilationTests
{
    private const string World = """
        package test:calls@1.0.0;

        interface host {
          resource item {
            constructor();
          }

          record parcel {
            items: list<item>,
            body: option<stream<u8>>,
            receipt: future<u32>,
          }

          refuse: async func(first: item, rest: parcel);
          accept: async func(first: item, rest: parcel);
          dropped: func() -> u32;
        }

        world caller {
          import host;
        }
        """;

    private const string Program = """

        public static class Program
        {
            public static async System.Threading.Tasks.Task<int> Main()
            {
                using var source = new System.Threading.CancellationTokenSource();
                var refused = HostImports.Refuse(HostImports.CreateItem(), Parcel(), source.Token);
                var accepted = HostImports.Accept(HostImports.CreateItem(), Parcel(), source.Token);
                if (HostImports.Dropped() != 0) return 1;
                source.Cancel();
                if (!await Canceled(accepted)) return 2;
                if (!await Canceled(refused)) return 3;
                // The refused call's three items, its stream and its future.
                return HostImports.Dropped() == 5 ? 42 : 100 + (int)HostImports.Dropped();
            }

            private static Parcel Parcel() => new(
                [HostImports.CreateItem(), HostImports.CreateItem()],
                new WitOption<System.IO.Stream>(new System.IO.MemoryStream()),
                System.Threading.Tasks.Task.FromResult(1u));

            private static async System.Threading.Tasks.Task<bool> Canceled(System.Threading.Tasks.Task call)
            {
                try
                {
                    await call;
                    return false;
                }
                catch (System.OperationCanceledException)
                {
                    return true;
                }
            }
        }
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACallThatNeverStartedGivesItsHandlesBack(bool optimize)
    {
        using var assets = TestAssets.Create();
        var witPath = Path.Combine(assets.Directory, "calls.wit");
        File.WriteAllText(witPath, World);
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        var document = services.GetRequiredService<IWitDocumentReader>().Read(witPath);
        var source = NetWasm.Wit.Bindings.WitBindingCompositionRoot.Create().Generate(
            document, new WitWorldSelector(new WitWorldSpecifierFormatter()).SelectWorld(document, "test:calls/caller@1.0.0")) + Program;
        var assembly = optimize
            ? assets.CompileOptimizedSource("SentHandles", source)
            : assets.CompileSource("SentHandles", source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "NetWasm.Wit.Test.Calls._1._0._0.Program",
            "Main",
            [],
            WasmTarget.Wasm32,
            WitPath: witPath,
            WitWorld: "test:calls/caller@1.0.0",
            EntryPointKind: CompilerEntryPointKind.ManagedExecutable));

        Assert.Equal(42, CompilerTestSupport.ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd,
            callbackEntry: true, entryExportName: "run"));
    }
}
