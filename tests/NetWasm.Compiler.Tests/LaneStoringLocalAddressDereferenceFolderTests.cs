// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The holders of a variable other than a vector go only when the fold then leaves the variable no address; the fold
// runs again from the original body with the holders of the variables it left an address kept.
public sealed class LaneStoringLocalAddressDereferenceFolderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly AddressedVariable Local = new(false, 0);
    private static readonly AddressedVariable Argument = new(true, 0);
    private static readonly AddressedVariable Other = new(false, 1);

    [Fact]
    public void RejectsANullBody()
    {
        var folder = new LaneStoringLocalAddressDereferenceFolder(
            new Forwarder([]), new Rewriter(), new Folder());

        Assert.Throws<ArgumentNullException>(() => folder.Rewrite(null!));
    }

    // A forwarding of vectors alone is folded once.
    [Fact]
    public void AForwardingOfNoOtherVariableFoldsOnce()
    {
        var body = Body(code => code.Return());
        var forwarded = Body(code => code.Op(CilOperation.Nop).Return());
        var folded = Body(code => code.Op(CilOperation.Nop).Op(CilOperation.Nop).Return());
        var references = new Forwarder([new(forwarded, [])]);
        var lanes = new Rewriter();

        var result = new LaneStoringLocalAddressDereferenceFolder(references, lanes, new Folder((forwarded, folded)))
            .Rewrite(body);

        Assert.Same(folded, result);
        Assert.Equal([body], references.Bodies);
        Assert.True(references.Accepted[0](Local));
        Assert.Equal([forwarded], lanes.Bodies);
    }

    // The fold left the forwarded variables no address, so their holders stay gone.
    [Fact]
    public void AVariableTheFoldFreesKeepsItsHoldersGone()
    {
        var body = Body(code => code.Return());
        var forwarded = Body(code => code.Op(CilOperation.Nop).Return());
        // Only a variable no holder held keeps an address.
        var folded = Body(code => code.Local(CilOperation.LoadLocalAddress, Other.Index).Op(CilOperation.Pop).Return());
        var references = new Forwarder([new(forwarded, [Local, Argument])]);

        var result = new LaneStoringLocalAddressDereferenceFolder(references, new Rewriter(),
            new Folder((forwarded, folded))).Rewrite(body);

        Assert.Same(folded, result);
        Assert.Single(references.Bodies);
    }

    // A forwarded local and argument the fold left an address keep their holders in a second forwarding of the
    // original body, which another forwarded variable still loses; the second forwarding's fold is the result.
    [Fact]
    public void AVariableTheFoldLeavesAnAddressKeepsItsHolders()
    {
        var body = Body(code => code.Return());
        var forwarded = Body(code => code.Op(CilOperation.Nop).Return());
        var folded = Body(code => code.Local(CilOperation.LoadLocalAddress, Local.Index)
            .Local(CilOperation.LoadArgumentAddress, Argument.Index).Op(CilOperation.Pop).Op(CilOperation.Pop).Return());
        var narrowed = Body(code => code.Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Return());
        var refolded = Body(code => code.Op(CilOperation.Pop).Return());
        var references = new Forwarder([new(forwarded, [Local, Argument, Other]), new(narrowed, [Other])]);

        var result = new LaneStoringLocalAddressDereferenceFolder(references, new Rewriter(),
            new Folder((forwarded, folded), (narrowed, refolded))).Rewrite(body);

        Assert.Same(refolded, result);
        Assert.Equal([body, body], references.Bodies);
        Assert.False(references.Accepted[1](Local));
        Assert.False(references.Accepted[1](Argument));
        Assert.True(references.Accepted[1](Other));
    }

    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 1);
        return new CilMethodBody(method, 8, [CliValueKind.I4, CliValueKind.I4], write(new CilBuilder()).Build());
    }

    // Returns the given forwardings in turn, keeping each body and acceptance it was given.
    private sealed class Forwarder(List<ByReferenceForwarding> results) : IByReferenceLocalForwarder
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public List<Func<AddressedVariable, bool>> Accepted { get; } = [];

        public ByReferenceForwarding Rewrite(CilMethodBody body, Func<AddressedVariable, bool> others)
        {
            Bodies.Add(body);
            Accepted.Add(others);
            var result = results[0];
            results.RemoveAt(0);
            return result;
        }
    }

    private sealed class Rewriter : IVectorLocalLaneStoreRewriter
    {
        public List<CilMethodBody> Bodies { get; } = [];

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Bodies.Add(body);
            return body;
        }
    }

    // Folds each given body to the one paired with it.
    private sealed class Folder(params (CilMethodBody From, CilMethodBody To)[] folds) : ILocalAddressDereferenceFolder
    {
        public CilMethodBody Rewrite(CilMethodBody body) => folds.First(fold => ReferenceEquals(fold.From, body)).To;
    }
}
