// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// Where the body a runtime-async method's lowering takes comes from, and which bodies are built once or run separately.
public sealed class RuntimeAsyncSourceReaderTests
{
    [Theory]
    [InlineData("own body", "decoded")]
    [InlineData("state machine", "state machine")]
    [InlineData("iterator", "iterator")]
    [InlineData("iterator disposal", "iterator")]
    public void AMethodsSourceIsItsMachinesItsIteratorsOrItsOwn(string kind, string source)
    {
        var method = With(Method("Run"), definition => kind switch
        {
            "state machine" => definition with { StateMachineMoveNext = Key(0x06000009) },
            "iterator" => definition with { AsyncIteratorMoveNext = Key(0x06000009) },
            "iterator disposal" => definition with { AsyncIteratorDisposeOf = Key(0x06000009) },
            _ => definition,
        });
        var bodies = new Dictionary<string, Bodies> { ["decoded"] = new(), ["state machine"] = new(), ["iterator"] = new() };
        var reader = new RuntimeAsyncSourceReader(bodies["decoded"], bodies["decoded"], bodies["state machine"], bodies["iterator"]);

        var read = reader.Read(method);

        Assert.Same(bodies[source].Body, read);
        Assert.All(bodies, entry => Assert.Equal(entry.Key == source ? [method] : [], entry.Value.Built));
        Assert.Equal(source == "decoded" ? Assembly : null, bodies["decoded"].Asked);
        Assert.Throws<ArgumentNullException>("method", () => reader.Read(null!));
    }

    [Fact]
    public void AKickoffsBodyIsBuiltOnce()
    {
        var bodies = new Bodies();
        var cached = new CachedStateMachineBodyBuilder(bodies);
        var kickoff = Method("Run");

        Assert.Same(bodies.Body, cached.Build(kickoff));
        Assert.Same(bodies.Body, cached.Build(Method("Run")));
        Assert.Same(kickoff, Assert.Single(bodies.Built));

        var other = Method("Run", declaring: Class("Other"));
        cached.Build(other);
        Assert.Equal([kickoff, other], bodies.Built);
        Assert.Throws<ArgumentNullException>("kickoff", () => cached.Build(null!));
    }

    [Fact]
    public void OnlyAWholeProgramCompilationSeparatesBodies()
    {
        var plain = Method("Run").Definition;
        var bodied = plain with { RuntimeAsyncBody = Key(0x06000009) };

        Assert.False(new NoSeparateRuntimeAsyncBodies().Separates(bodied));
        Assert.True(new SeparateRuntimeAsyncBodies().Separates(bodied));
        Assert.False(new SeparateRuntimeAsyncBodies().Separates(plain));
    }

    // One body for every method, by whichever way it is asked for.
    private sealed class Bodies : IStateMachineBodyBuilder, ICilDecoderFactory, ICilDecoder, IManagedAssemblyResolver
    {
        public CilMethodBody Body { get; } = NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures.Body((CilOperation.Return, null));
        public List<MethodInstanceModel> Built { get; } = [];
        public AssemblyIdentity? Asked { get; private set; }

        public CilMethodBody Build(MethodInstanceModel kickoff)
        {
            Built.Add(kickoff);
            return Body;
        }

        public ICilDecoder Create() => this;

        public CilMethodBody Decode(ManagedAssembly source, MethodInstanceModel method) => Build(method);

        public ManagedAssembly Resolve(AssemblyIdentity identity)
        {
            Asked = identity;
            return null!;
        }
    }
}
