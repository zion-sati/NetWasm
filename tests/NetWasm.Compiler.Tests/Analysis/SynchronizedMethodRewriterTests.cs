// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// A synchronized method's body is the lock statement .NET's runtime puts around it: its object or its type in a local,
// a try that enters it and runs the body with each return leaving to one return, and a finally that exits it.
public sealed class SynchronizedMethodRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("SynchronizedFixture");
    private static readonly EntityKey MonitorKey = new(Assembly, 0x02000001);
    private static readonly EntityKey TypeKey = new(Assembly, 0x02000002);
    private static readonly EntityKey OwnerKey = new(Assembly, 0x02000003);
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false);
    private static readonly CliTypeIdentity SystemType = CliTypeIdentity.Named(Assembly, "System", "Type", false);
    private static readonly MethodDefinitionModel Enter = Static(0x06000001, MonitorKey, "Enter", 2);
    private static readonly MethodDefinitionModel ExitHeld = Static(0x06000002, MonitorKey, "ExitHeld", 1);
    private static readonly MethodDefinitionModel TypeFromHandle = new(new(Assembly, 0x06000003), TypeKey,
        "GetTypeFromHandle", true, new MethodSignatureModel(SystemType, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]), 0);
    // Namesakes that are not the members: an instance Enter of two parameters, and a second static Enter of one.
    private static readonly MethodDefinitionModel InstanceEnter = new(new(Assembly, 0x06000004), MonitorKey, "Enter",
        false, MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.ManagedReference, CliValueKind.ManagedReference), 0);
    private static readonly MethodDefinitionModel EnterOne = Static(0x06000005, MonitorKey, "Enter", 1);

    [Fact]
    public void AMethodNotSynchronizedIsLeftAlone()
    {
        var fixture = new Fixture();
        var body = Body(Definition(synchronized: false), [Op(CilOperation.Return)]);

        Assert.Same(body, fixture.Rewriter().Rewrite(body));
        Assert.Equal(0, fixture.Lookups);
    }

    // ldarg.0; ldc.i4.1; bgt.s 0 (back to the first instruction); ret: the branch lands on the body, not the entry.
    [Fact]
    public void AnInstanceMethodLocksItsObjectAndItsLoopStaysInsideTheTry()
    {
        var body = Body(Definition(), [Op(CilOperation.LoadArgument, new CilOperand.Index(0)), Op(CilOperation.Pop),
            Op(CilOperation.LoadArgument, new CilOperand.Index(0)), Op(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
            Op(CilOperation.Return)]);

        var rewritten = new Fixture().Rewriter().Rewrite(body);

        Assert.Equal(
        [
            "LoadArgument 0", "StoreLocal 1", "LoadInt32 0", "StoreLocal 2",
            "LoadLocal 1", "LoadLocalAddress 2", "Call Enter",
            "LoadArgument 0", "Pop", "LoadArgument 0", "BranchIfTrue 7", "Leave 17",
            "LoadLocal 2", "BranchIfFalse 16", "LoadLocal 1", "Call ExitHeld", "EndFinally",
            "Return",
        ], Describe(rewritten));
        Assert.Equal([CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4], rewritten.Locals);
        Assert.Equal(Owner, rewritten.LocalSignatureTypes[1]);
        Assert.Equal(new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 8, 12, 5, null, null),
            Assert.Single(rewritten.ExceptionRegions));
        Assert.All(rewritten.Instructions.Select((instruction, index) => (instruction, index)), pair =>
            Assert.Equal((pair.index, pair.index + 1), (pair.instruction.Offset, pair.instruction.NextOffset)));
    }

    // A static method locks its type and returns its value through a local; the body's own region, which ends where the
    // body does, keeps its place inside the new one.
    [Fact]
    public void AStaticMethodLocksItsTypeAndReturnsThroughALocal()
    {
        var definition = Definition(isStatic: true, returns: CliValueKind.I8);
        var body = Body(definition, [Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(5)), Op(CilOperation.Return),
            Op(CilOperation.Pop), Op(CilOperation.Rethrow)]) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 4, 4, 4, OwnerKey, null)],
        };

        var rewritten = new Fixture().Rewriter().Rewrite(body);

        Assert.Equal(
        [
            "LoadTypeToken Owner", "Call GetTypeFromHandle", "StoreLocal 1", "LoadInt32 0", "StoreLocal 2",
            "LoadLocal 1", "LoadLocalAddress 2", "Call Enter",
            "LoadInt64 5", "StoreLocal 3", "Leave 18", "Pop", "Rethrow",
            "LoadLocal 2", "BranchIfFalse 17", "LoadLocal 1", "Call ExitHeld", "EndFinally",
            "LoadLocal 3", "Return",
        ], Describe(rewritten));
        Assert.Equal([CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I8], rewritten.Locals);
        Assert.Equal(SystemType, rewritten.LocalSignatureTypes[1]);
        Assert.Equal(
        [
            new CilExceptionRegion(CilExceptionRegionKind.Catch, 8, 3, 11, 2, OwnerKey, null),
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 5, 8, 13, 5, null, null),
        ], rewritten.ExceptionRegions);
        Assert.Equal(2, rewritten.MaxStack);
    }

    [Fact]
    public void AValueTypesSynchronizedMethodFailsTheBuild()
    {
        var definition = Definition();
        var body = Body(definition, [Op(CilOperation.Return)]) with
        {
            MethodInstance = new(definition, CliTypeIdentity.Named(Assembly, "Fixture", "Value", true), [], definition.Signature),
        };

        var error = Assert.Throws<CompilerException>(() => new Fixture().Rewriter().Rewrite(body));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASynchronizedAsyncMethodFailsTheBuild(bool body)
    {
        var definition = body
            ? Definition() with { RuntimeAsyncBodyOf = new EntityKey(Assembly, 0x06000099) }
            : Definition() with { IsRuntimeAsync = true };

        var error = Assert.Throws<CompilerException>(() => new Fixture().Rewriter().Rewrite(Body(definition, [Op(CilOperation.Return)])));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
    }

    [Fact]
    public void ABodyWithoutAnInstanceIsAnError()
    {
        var body = Body(Definition(), [Op(CilOperation.Return)]) with { MethodInstance = null };

        Assert.Throws<InvalidOperationException>(() => new Fixture().Rewriter().Rewrite(body));
    }

    [Fact]
    public void AMonitorWithoutTheMembersIsRefused()
    {
        var error = Assert.Throws<CompilerException>(() =>
            new Fixture(withHeld: false).Rewriter().Rewrite(Body(Definition(), [Op(CilOperation.Return)])));

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
    }

    [Fact]
    public void TheMembersAreFoundOnce()
    {
        var fixture = new Fixture();
        var rewriter = fixture.Rewriter();

        rewriter.Rewrite(Body(Definition(), [Op(CilOperation.Return)]));
        rewriter.Rewrite(Body(Definition(isStatic: true), [Op(CilOperation.Return)]));

        Assert.Equal(3, fixture.Lookups);
    }

    [Fact]
    public void TheDependenciesAreRequired()
    {
        var fixture = new Fixture();
        Assert.Throws<ArgumentNullException>(() => new SynchronizedMethodRewriter(null!, fixture, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new SynchronizedMethodRewriter(fixture, null!, fixture, fixture));
        Assert.Throws<ArgumentNullException>(() => new SynchronizedMethodRewriter(fixture, fixture, null!, fixture));
        Assert.Throws<ArgumentNullException>(() => new SynchronizedMethodRewriter(fixture, fixture, fixture, null!));
        Assert.Throws<ArgumentNullException>(() => fixture.Rewriter().Rewrite(null!));
    }

    private static string[] Describe(CilMethodBody body) =>
    [
        .. body.Instructions.Select(instruction => instruction.Operand switch
        {
            CilOperand.None => instruction.Operation.ToString(),
            CilOperand.Index index => $"{instruction.Operation} {index.Value}",
            CilOperand.ConstantI4 constant => $"{instruction.Operation} {constant.Value}",
            CilOperand.ConstantI8 constant => $"{instruction.Operation} {constant.Value}",
            CilOperand.BranchTarget target => $"{instruction.Operation} {target.Offset}",
            CilOperand.MethodInstance method => $"{instruction.Operation} {method.Value.Definition.Name}",
            CilOperand.TypeIdentity type => $"{instruction.Operation} {(type.Value.Equals(Owner) ? "Owner" : type.Value.CanonicalName)}",
            var other => $"{instruction.Operation} {other}",
        }),
    ];

    private static (CilOperation Operation, CilOperand Operand) Op(CilOperation operation, CilOperand? operand = null) =>
        (operation, operand ?? new CilOperand.None());

    // Each instruction's offset is twice its index, so a mapping that kept old offsets shows.
    private static CilMethodBody Body(MethodDefinitionModel definition, (CilOperation Operation, CilOperand Operand)[] code) =>
        new(definition, 1, [CliValueKind.I4],
            [.. code.Select((op, at) => new CilInstruction(at * 2, at * 2 + 2, op.Operation, op.Operand switch
            {
                CilOperand.BranchTarget target => new CilOperand.BranchTarget(target.Offset * 2),
                var operand => operand,
            }))])
        {
            MethodInstance = new(definition, Owner, [], definition.Signature),
            LocalSignatureTypes = [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
        };

    private static MethodDefinitionModel Definition(bool synchronized = true, bool isStatic = false,
        CliValueKind returns = CliValueKind.Void) =>
        new(new(Assembly, 0x06000010), OwnerKey, "Locked", isStatic, MethodSignatureModel.Create(returns), 0)
        {
            IsSynchronized = synchronized,
        };

    private static MethodDefinitionModel Static(int token, EntityKey owner, string name, int parameters) =>
        new(new(Assembly, token), owner, name, true,
            MethodSignatureModel.Create(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]), 0);

    private sealed class Fixture(bool withHeld = true) : IMethodRepository, IMethodInstanceResolver, ISymbolFormatter, ITypeFinder
    {
        public int Lookups { get; private set; }

        internal SynchronizedMethodRewriter Rewriter() => new(this, this, this, this);

        public MethodDefinitionModel GetMethod(EntityKey key) =>
            new[] { Enter, ExitHeld, TypeFromHandle, InstanceEnter, EnterOne }.Single(method => method.Key == key);

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken, string methodDisplayName,
            int ilOffset, CliGenericContext? genericContext = null)
        {
            var definition = GetMethod(new(source, metadataToken));
            return new(definition, Owner, [], definition.Signature);
        }

        public string Format(EntityKey key) => key.ToString();

        public string Format(MethodDefinitionModel method) => method.Name;

        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            Lookups++;
            return fullName switch
            {
                "System.Threading.Monitor" => new(MonitorKey, "System.Threading", "Monitor", false, [],
                    withHeld ? [InstanceEnter.Key, EnterOne.Key, Enter.Key, ExitHeld.Key] : [InstanceEnter.Key, EnterOne.Key, Enter.Key]),
                "System.Type" => new(TypeKey, "System", "Type", false, [], [TypeFromHandle.Key]),
                _ => throw new KeyNotFoundException(fullName),
            };
        }
    }
}
