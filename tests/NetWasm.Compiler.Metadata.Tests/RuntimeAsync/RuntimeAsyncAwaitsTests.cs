// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync;

// An await of a call's task through ConfigureAwait with a constant, as Roslyn writes it: `call M; ldc.i4 b; callvirt
// Task.ConfigureAwait(bool); call Await(configured)`.
public sealed class RuntimeAsyncAwaitsTests
{
    private static readonly AssemblyIdentity Assembly = new("Awaits");
    private static readonly CliTypeIdentity Task = CliTypeIdentity.Named(Assembly, "System.Threading.Tasks", "Task", false);
    private static readonly CliTypeIdentity TaskLike = CliTypeIdentity.Named(Assembly, "Fixture", "TaskLike", false);
    private static readonly CliTypeIdentity Configured =
        CliTypeIdentity.Named(Assembly, "System.Runtime.CompilerServices", "ConfiguredTaskAwaitable", true);

    // Roslyn's shape takes the call directly and drops what configured its task; a branch to the ConfigureAwait or to
    // its constant, or a ConfigureAwait of a type that is no task (a type of the program's with a ConfigureAwait of its
    // own), is not that shape, nor is one a branch enters at its Await.
    [Theory]
    [InlineData("as Roslyn writes it", true)]
    [InlineData("a branch to the Await", false)]
    [InlineData("a branch to the ConfigureAwait", false)]
    [InlineData("a branch to the constant", false)]
    [InlineData("a ConfigureAwait of another type", false)]
    public void TakesOnlyRoslynsConfiguredCall(string change, bool taken)
    {
        var configure = Method(change == "a ConfigureAwait of another type" ? TaskLike : Task, "ConfigureAwait", Configured,
            CliTypeIdentity.Primitive("bool", CliValueKind.I4));
        CilInstruction[] instructions =
        [
            new(0, 5, CilOperation.Call, new CilOperand.MethodInstance(Method(TaskLike, "Run", Task))),
            new(5, 6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(6, 11, CilOperation.CallVirtual, new CilOperand.MethodInstance(configure)),
            new(11, 16, CilOperation.Call, new CilOperand.MethodInstance(Method(TaskLike, "Await", CliTypeIdentity.Primitive("void", CliValueKind.Void), Configured))),
        ];
        HashSet<int> targets = change switch
        {
            "a branch to the Await" => [11],
            "a branch to the ConfigureAwait" => [6],
            "a branch to the constant" => [5],
            _ => [],
        };

        var found = RuntimeAsyncAwaits.ConfiguredCall([.. instructions], 3, targets, [], (call, task) => call == 0 && task == Task ? 0 : null);

        if (!taken)
        {
            Assert.Null(found);
            return;
        }
        var (callOffset, dropped, continuesAnywhere, awaited) = Assert.NotNull(found);
        Assert.Equal(0, callOffset);
        Assert.Equal([5, 6], dropped);
        Assert.True(continuesAnywhere);
        Assert.Equal(Task, awaited);
    }

    private static MethodInstanceModel Method(CliTypeIdentity owner, string name, CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(result, [.. parameters]);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), name, false, signature, 1);
        return new(definition, owner, [], signature);
    }
}
