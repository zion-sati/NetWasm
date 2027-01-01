// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class ReachabilityRootSeederTests
{
    private const string JavaScript = "System.Runtime.InteropServices.JavaScript";
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Text =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Bytes = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("u1", CliValueKind.I4));

    private readonly ExpansionSession _closure = new();

    private World World => _closure.World;

    [Fact]
    public void SeedsTheRootsThenTheEntryPointThenTheExports()
    {
        World.Define("Test.Program", 0, "Rooted", "Invoked", "Main", "Exported");
        var (kept, identity) = World.Define("Test.Kept");
        var field = new EntityKey(Assembly, 0x04000001);

        Seeder().Seed(_closure.Session, Method("Main"),
            new ReachabilityRoots([kept], [field], [Method("Rooted").Key]) { InvokedMethods = [Method("Invoked").Key] },
            [new ProgramExport("exported", Method("Exported").Key)]);

        Assert.Equal(["Rooted", "Invoked", "Main", "Exported"], _closure.Ledger.Pending.Select(method => method.Definition.Name));
        Assert.Contains(kept, _closure.Ledger.Types);
        Assert.True(_closure.Ledger.TypeDependencyPaths[identity.CanonicalName].IsEmpty);
        Assert.Equal([field], _closure.Ledger.Fields);
        // Only the invoked root enters its type as a call does.
        Assert.Contains(Method("Invoked").DeclaringType, _closure.Ledger.Types);
        Assert.Empty(_closure.Ledger.ImplicitExceptions);
    }

    // The host calls them, so the constructor that a call of the method runs first is the program's too.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMethodTheHostCallsBringsItsClassesStaticConstructor(bool isEntryPoint)
    {
        World.Define("Test.Program", 0, ".cctor", "Called");
        World.Triggers.Add(Method("Called").Key);

        Seeder().Seed(_closure.Session, isEntryPoint ? Method("Called") : null, ReachabilityRoots.Empty,
            isEntryPoint ? [] : [new ProgramExport("called", Method("Called").Key)]);

        Assert.Equal([Method(".cctor").Key], _closure.Ledger.StaticInitializers);
        Assert.Equal(["Called", ".cctor"], _closure.Ledger.Pending.Select(method => method.Definition.Name));
    }

    // A program that runs may hold objects of a type that no method makes any more.
    [Fact]
    public void AnAllocatedTypeKeepsItsFinalizer()
    {
        var (_, plain) = World.Define("Test.Plain");
        var (key, finalized) = World.Define("Test.Finalized", 0, "Finalize");
        var finalizer = new MethodInstanceModel(Method("Finalize", "Test.Finalized"), finalized, [], MethodSignatureModel.Create(CliValueKind.Void));
        World.Finalizers.Add(finalized, finalizer);

        Seeder().Seed(_closure.Session, null, ReachabilityRoots.Empty with { AllocatedTypes = [plain, finalized] }, []);

        Assert.Equal([KeyValuePair.Create(finalized, finalizer)], _closure.Ledger.Finalizers);
        Assert.Equal(["Finalize"], _closure.Ledger.Pending.Select(method => method.Definition.Name));
        Assert.Contains(key, _closure.Ledger.Types);
    }

    [Fact]
    public void SeedsNothingWithoutRoots()
    {
        Seeder().Seed(_closure.Session, null, ReachabilityRoots.Empty, []);

        Assert.Empty(_closure.Ledger.Pending);
        Assert.Empty(_closure.Ledger.Types);
    }

    [Theory]
    [InlineData("entry point")]
    [InlineData("method root")]
    [InlineData("invoked method root")]
    [InlineData("export")]
    public void RejectsAnOpenGenericRoot(string role)
    {
        World.Define("Test.Open", 1, "Run");
        var run = Method("Run", "Test.Open");

        var exception = Assert.Throws<CompilerException>(() => Seeder().Seed(_closure.Session,
            role == "entry point" ? run : null,
            new ReachabilityRoots([], [], role == "method root" ? [run.Key] : [])
            {
                InvokedMethods = role == "invoked method root" ? [run.Key] : [],
            },
            role == "export" ? [new ProgramExport("run", run.Key)] : []));

        Assert.StartsWith($"open generic {role} 'Run'", exception.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Empty(_closure.Ledger.Pending);
    }

    [Fact]
    public void AnExportTakingAStringCanFailAtItsBoundary()
    {
        DefineBoundary();
        Export(isJavaScript: true, Void, Text, Int32);

        Assert.True(_closure.Ledger.ImplicitExceptions.SetEquals([ManagedExceptionKind.JSException, ManagedExceptionKind.OutOfMemory]));
        Assert.True(_closure.Ledger.AllocatedTypes.SetEquals([Identity($"{JavaScript}.JSException"), Identity("System.OutOfMemoryException")]));
        Assert.DoesNotContain(World.FindType("System.Array", "a test").Key, _closure.Ledger.Types);
    }

    [Fact]
    public void AnExportTakingHostObjectsAllocatesTheirWrappers()
    {
        DefineBoundary();
        var hostObject = Identity($"{JavaScript}.JSObject");
        Export(isJavaScript: true, Void, hostObject, hostObject);

        Assert.Contains(World.FindType($"{JavaScript}.JSObject", "a test").Key, _closure.Ledger.Types);
        Assert.Contains(hostObject, _closure.Ledger.AllocatedTypes);
    }

    [Fact]
    public void AnExportTakingANumberArrayAllocatesTheArray()
    {
        DefineBoundary();
        Export(isJavaScript: true, Void, Bytes);

        Assert.Contains(Bytes, _closure.Ledger.ConstructedTypes);
        Assert.Contains(Bytes, _closure.Ledger.AllocatedTypes);
        Assert.Contains(World.FindType("System.Array", "a test").Key, _closure.Ledger.Types);
        Assert.Contains(World.FindType("System.Byte", "a test").Key, _closure.Ledger.Types);
    }

    [Fact]
    public void AnExportReturningAHostObjectReadsItsHandle()
    {
        DefineBoundary();
        Export(isJavaScript: true, Identity($"{JavaScript}.JSObject"), Int32);

        Assert.Contains(World.FindType($"{JavaScript}.JSObject", "a test").Key, _closure.Ledger.Types);
        Assert.Empty(_closure.Ledger.AllocatedTypes);
        Assert.Empty(_closure.Ledger.ImplicitExceptions);
    }

    [Fact]
    public void AnotherKindOfExportHasNoJavaScriptBoundary()
    {
        DefineBoundary();
        var hostObject = Identity($"{JavaScript}.JSObject");
        Export(isJavaScript: false, hostObject, Text, hostObject, Bytes);

        Assert.Empty(_closure.Ledger.Types);
        Assert.Empty(_closure.Ledger.AllocatedTypes);
        Assert.Empty(_closure.Ledger.ImplicitExceptions);
        Assert.Equal("Exported", Assert.Single(_closure.Ledger.Pending).Definition.Name);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Seeder().Seed(null!, null, ReachabilityRoots.Empty, []));
        Assert.Throws<ArgumentNullException>(() => Seeder().Seed(_closure.Session, null, null!, []));
        Assert.Throws<ArgumentNullException>(() => Seeder().Seed(_closure.Session, null, ReachabilityRoots.Empty, null!));
    }

    private void DefineBoundary()
    {
        World.Define($"{JavaScript}.JSException");
        World.Define($"{JavaScript}.JSObject");
        World.Define("System.OutOfMemoryException");
        World.Define("System.Array");
        World.Define("System.Byte");
        World.Define(RuntimeExceptionGetters.TypeName, 0,
            RuntimeExceptionGetters.MethodName(ManagedExceptionKind.JSException),
            RuntimeExceptionGetters.MethodName(ManagedExceptionKind.OutOfMemory));
        World.Define("Test.Program", 0, "Exported");
    }

    private void Export(bool isJavaScript, CliTypeIdentity returns, params CliTypeIdentity[] parameters)
    {
        var method = Method("Exported") with
        {
            Signature = new MethodSignatureModel(returns, [.. parameters]),
            JSExport = isJavaScript ? new InteropExportDeclaration(null) : null,
        };
        World.Declare(method);
        Seeder().Seed(_closure.Session, null, ReachabilityRoots.Empty, [new ProgramExport("exported", method.Key)]);
    }

    private MethodDefinitionModel Method(string name, string type = "Test.Program") =>
        World.FindType(type, "a test").Methods.Select(World.GetMethod).Single(method => method.Name == name);

    private CliTypeIdentity Identity(string fullName) => World.GetTypeIdentity(World.FindType(fullName, "a test").Key);

    private ReachabilityRootSeeder Seeder() => new(World, World, World, World);
}
