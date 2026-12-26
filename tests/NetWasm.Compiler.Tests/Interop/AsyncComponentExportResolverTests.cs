// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Interop;

public sealed class AsyncComponentExportResolverTests
{
    private const string Start = "[async-lift]run";
    private const string Callback = "[callback][async-lift]run";
    private static readonly AssemblyIdentity Application = new("application");
    private static readonly AssemblyIdentity Library = new("library");

    [Fact]
    public void AStartBringsTheCallbackOfItsOwnAssembly()
    {
        var start = Lift(Application, 1, Start);

        Assert.Equal<AsyncComponentExport>([new(Start, start.Key)], Resolve(
            [Lift(Library, 1, Start), Lift(Library, 2, Callback), start], Function("run", "async-freestanding")));

        var callback = Lift(Application, 2, Callback);
        Assert.Equal<AsyncComponentExport>([new(Start, start.Key), new(Callback, callback.Key)], Resolve(
            [callback, Lift(Library, 2, Callback), start], Function("run", "async-freestanding")));
    }

    [Fact]
    public void AnInterfacesFunctionIsNamedByItsWorldKey()
    {
        var method = Lift(Library, 1, "[async-lift]pkg:api/iface@1.0.0#[method]file.read");
        var plain = Lift(Library, 2, "[async-lift]pkg:api/iface@1.0.0#size");

        var exports = Resolve([method, plain], new WitWorldItem("pkg:api/iface@1.0.0", 0, null));

        Assert.Equal<AsyncComponentExport>([new(method.WitExport!.FunctionName, method.Key)], exports);
    }

    [Fact]
    public void OnlyTheWorldsAsynchronousFunctionsAreBound()
    {
        var other = Lift(Library, 1, "[async-lift]other");
        var synchronous = Lift(Library, 2, Start);
        var ordinary = Lift(Library, 3, Start) with { WitExport = new(string.Empty, Start) };
        var unmarked = Lift(Library, 4, Start) with { WitExport = null };

        Assert.Empty(Resolve([other, synchronous], Function("run", "freestanding")));
        Assert.Empty(Resolve([other, ordinary, unmarked], Function("run", "async-freestanding")));
    }

    [Fact]
    public void TwoLibrariesMayNotBindOneFunction()
    {
        var failure = Assert.Throws<CompilerException>(() => Resolve(
            [Lift(Library, 1, Start), Lift(new("other"), 1, Start)], Function("run", "async-freestanding")));

        Assert.Equal(DiagnosticCode.ComponentContract, failure.Diagnostic.Code);
        Assert.Contains("component export '[async-lift]run' has conflicting managed bindings in library, other; reference one of them",
            failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingArgumentsAreRejected()
    {
        var resolver = new AsyncComponentExportResolver(new Bindings());
        var world = World();
        var metadata = Snapshot([]);

        Assert.Throws<ArgumentNullException>("bindings", () => new AsyncComponentExportResolver(null!));
        Assert.Throws<ArgumentNullException>("metadata", () => resolver.Resolve(null!, Document(world), world));
        Assert.Throws<ArgumentNullException>("document", () => resolver.Resolve(metadata, null!, world));
        Assert.Throws<ArgumentNullException>("world", () => resolver.Resolve(metadata, Document(world), null!));
    }

    private static ImmutableArray<AsyncComponentExport> Resolve(ImmutableArray<MethodDefinitionModel> methods, params WitWorldItem[] exports)
    {
        var world = World(exports);
        return new AsyncComponentExportResolver(new Bindings()).Resolve(Snapshot(methods), Document(world), world);
    }

    private static WitWorldItem Function(string name, string kind) => new(name, null, new WitFunction(name, [], null, new(kind)));

    private static WitWorld World(params WitWorldItem[] exports) => new(0, "world", "pkg:api", [], [.. exports]);

    private static WitDocument Document(WitWorld world) => new(
        [],
        [new WitInterface(0, "iface", "pkg:api", ImmutableDictionary<string, int>.Empty,
            [new("[method]file.read", [], null, new("async-method")), new("size", [], null, new("freestanding"))])],
        [world],
        [],
        "{}");

    private static MetadataCompilationSnapshot Snapshot(ImmutableArray<MethodDefinitionModel> methods) => new([], Application, [], methods, []);

    private static MethodDefinitionModel Lift(AssemblyIdentity assembly, int token, string name) => new(
        new EntityKey(assembly, 0x06000000 + token), new EntityKey(assembly, 0x02000001), $"Method{token}", IsStatic: true,
        MethodSignatureModel.Create(CliValueKind.I4), RelativeVirtualAddress: 1)
    {
        WitExport = new(string.Empty, name) { IsComponentLift = true },
    };

    // The application's own candidates before a library's.
    private sealed class Bindings : IWitManagedBindingSelector
    {
        public ImmutableArray<MethodDefinitionModel> Select(
            MetadataCompilationSnapshot metadata, IEnumerable<MethodDefinitionModel> candidates)
        {
            var all = candidates.ToImmutableArray();
            var own = all.Where(static method => method.Key.Assembly == Application).ToImmutableArray();
            return own.IsEmpty ? all : own;
        }
    }
}
