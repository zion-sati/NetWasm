// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;

using static FieldLocalsKit;

public sealed class LoopFieldMethodReaderTests
{
    [Fact]
    public void ReadsTheStructLocalsTheLoopsAddress()
    {
        var (method, loop) = Last(Body(static code => code.Of(1).Call(Keeper).Of(0).Inner(Wide).Call(Keeper)
            .Loop(2, static inner => inner.Of(0).Read(Count).Drop()).Int(0).Return()));

        Assert.Equal("4 wide, 9 count", string.Join(", ", method.Uses.OrderBy(static at => at.Key)
            .Select(static at => $"{at.Key} {Render(at.Value.Single().Path)}")));
        Assert.Equal("0: 4", string.Join(", ", method.Kept.Select(static of => $"{of.Key}: {string.Join(' ', of.Value)}")));
        Assert.Equal(7, loop.Jump);
        Assert.Equal(CliValueKind.ManagedAddress, method.Stacks[9].Single());
        Assert.Equal(method.Body.Instructions.Length, method.EarliestReturns.Length);
        Assert.Equal(method.Body.Instructions.Length, method.Handlers.Length);
    }

    // Whichever field a call that is done with the address was given, it may have changed any, inside the loop or out.
    [Fact]
    public void ACallThatWasDoneWithTheAddressReachesTheWholeStruct()
    {
        var (method, _) = Last(Body(static code => code.Of(0).Inner(Wide).Call(Grower)
            .Loop(2, static inner => inner.Of(0).Inner(Wide).Call(Grower)).Int(0).Return()));

        Assert.Equal(["all", "all"], method.Uses.OrderBy(static at => at.Key).Select(static at => Render(at.Value.Single().Path)));
        Assert.All(method.Kept.Values, static kept => Assert.Empty(kept));
    }

    [Fact]
    public void ReadsTheObjectsWhoseFieldsTheLoopsRead()
    {
        var (method, loop) = LastOfObjects(ObjectBody(static code => code.New(Make).Set(6)
            .Loop(2, static inner => inner.Get(6).Read(Stock).Drop()).Get(6).Call(Stash).Int(0).Return()));

        Assert.Equal("6 stock Read, 16 all Kept", string.Join(", ", method.Uses.OrderBy(static at => at.Key)
            .Select(static at => $"{at.Key} {Render(at.Value.Single().Path)} {at.Value.Single().Kind}")));
        Assert.Equal([loop], method.Owners[6]);
    }

    public static TheoryData<string> Shapes() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void AMethodWhoseLoopsAddressNoStructIsNotRead(string shape) => Assert.Null(Read(Body(code => Cases[shape](code).Int(0).Return())));

    [Fact]
    public void RejectsMissingInputs()
    {
        var (handlers, kept, returns) = (new HandlerInstructionFinder(), new PassedAddressResolver(Keepers(Callees), Outlived, new ArgumentTypeReader()),
            new EarliestReturnFinder());
        const CilOperation Push = CilOperation.LoadLocalAddress;
        var owners = new AddressedStructFinder();
        var body = Body(static code => code.Int(0).Return());
        var layout = Layouts.Read(body);

        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(null!, Stacks, handlers, Uses, kept, returns, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, null!, handlers, Uses, kept, returns, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, Stacks, null!, Uses, kept, returns, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, Stacks, handlers, null!, kept, returns, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, Stacks, handlers, Uses, null!, returns, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, Stacks, handlers, Uses, kept, null!, owners, Push));
        Assert.Throws<ArgumentNullException>(() => new LoopFieldMethodReader(Graphs, Stacks, handlers, Uses, kept, returns, null!, Push));
        Assert.Throws<ArgumentNullException>(() => owners.Find(null!, layout, []));
        Assert.Throws<ArgumentNullException>(() => owners.Find(body, layout, null!));
        Assert.Throws<ArgumentNullException>(() => Methods.Read(null!, layout, []));
        Assert.Throws<ArgumentNullException>(() => Methods.Read(body, null!, []));
        Assert.Throws<ArgumentNullException>(() => Methods.Read(body, layout, null!));
    }

    private static readonly MethodBranchLayoutReader Layouts = new(new NonFallthroughEntryFinder());

    private static LoopFieldMethod? Read(CilMethodBody body)
    {
        var layout = Layouts.Read(body);
        return Methods.Read(body, layout, new RoslynLoopFinder().Find(layout));
    }

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Cases = new()
    {
        ["no loop"] = static code => code.Of(0).Read(Count).Drop(),
        ["a struct addressed outside the loop"] = static code => code.Of(0).Read(Count).Drop().Loop(2, static inner => inner.Op(CilOperation.Nop)),
        ["an integer addressed in the loop"] = static code => code.Loop(2, static inner => inner.Of(3).Drop()),
    };
}
