// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class RememberingMethodBodyReaderTests
{
    private static readonly AssemblyIdentity Assembly = new("remembered");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "", "T", false);

    // Two calls of a method name it by instances of their own.
    [Fact]
    public void AMethodAskedForAgainIsReadOnce()
    {
        var bodies = new Bodies();
        var reader = new RememberingMethodBodyReader(bodies);
        var definition = Definition(1);

        var first = reader.ReadMethodBody(Instance(definition));

        Assert.Same(first, reader.ReadMethodBody(Instance(definition)));
        Assert.Single(bodies.Read);
    }

    // The names tell the instantiations of one definition apart, and the definition two with one name.
    [Fact]
    public void AnotherMethodHasABodyOfItsOwn()
    {
        var bodies = new Bodies();
        var reader = new RememberingMethodBodyReader(bodies);
        var definition = Definition(1);
        MethodInstanceModel[] methods =
        [
            Instance(definition),
            Instance(definition) with { MethodArguments = [CliTypeIdentity.FromStackKind(CliValueKind.I4)] },
            Instance(Definition(1)),
        ];

        foreach (var method in methods) Assert.Same(method, reader.ReadMethodBody(method).MethodInstance);

        Assert.Equal(methods, bodies.Read, ReferenceEqualityComparer.Instance);
    }

    // More methods than there are places: each gets its own body, whichever took its place before.
    [Fact]
    public void AMethodWhosePlaceWasTakenIsReadAgain()
    {
        var bodies = new Bodies();
        var reader = new RememberingMethodBodyReader(bodies);
        var methods = Enumerable.Range(1, RememberingMethodBodyReader.Places + 1).Select(token => Instance(Definition(token))).ToArray();

        for (var round = 0; round < 2; round++)
        {
            foreach (var method in methods) Assert.Same(method, reader.ReadMethodBody(method).MethodInstance);
        }

        Assert.InRange(bodies.Read.Count, methods.Length + 1, 2 * methods.Length);
    }

    [Fact]
    public void AMethodThatCannotBeReadFailsEachTime()
    {
        var reader = new RememberingMethodBodyReader(new Bodies { Fails = true });
        var method = Instance(Definition(1));

        Assert.Throws<CompilerException>(() => reader.ReadMethodBody(method));
        Assert.Throws<CompilerException>(() => reader.ReadMethodBody(method));
    }

    [Fact]
    public void ADefinitionIsReadForItsOwnInstance()
    {
        var bodies = new Bodies();
        var definition = Definition(1);

        Assert.Same(definition, new RememberingMethodBodyReader(bodies).ReadMethodBody(definition).Method);
        Assert.Same(definition, Assert.Single(bodies.Read).Definition);
    }

    [Fact]
    public void ArgumentsAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RememberingMethodBodyReader(null!));
        Assert.Throws<ArgumentNullException>(() => new RememberingMethodBodyReader(new Bodies()).ReadMethodBody((MethodInstanceModel)null!));
    }

    private static MethodDefinitionModel Definition(int row) => new(new(Assembly, 0x06000000 + row), new(Assembly, 0x02000002), "M", true,
        new MethodSignatureModel(CliValueKind.Void, []), 1);

    private static MethodInstanceModel Instance(MethodDefinitionModel definition) => new(definition, Owner, [], definition.Signature);

    private sealed class Bodies : IMethodBodyReader
    {
        public List<MethodInstanceModel> Read { get; } = [];

        public bool Fails { get; init; }

        public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => ReadMethodBody(Instance(method));

        public CilMethodBody ReadMethodBody(MethodInstanceModel method)
        {
            if (Fails) throw new CompilerException(new(DiagnosticCode.MissingApi, "missing"));
            Read.Add(method);
            return new(method.Definition, 1, [], [new(0, 1, CilOperation.Return, new CilOperand.None())]) { MethodInstance = method };
        }
    }
}
