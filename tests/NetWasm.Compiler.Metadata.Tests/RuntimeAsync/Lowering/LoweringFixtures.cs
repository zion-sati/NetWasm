// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

// Method, type and field models built by hand, and the readable text of emitted elements.
internal static class LoweringFixtures
{
    public static readonly AssemblyIdentity Assembly = new("lowering");

    public static readonly CliTypeIdentity Nothing = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    public static readonly CliTypeIdentity Integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);

    public static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    public static EntityKey Key(int token) => new(Assembly, token);

    public static CliTypeIdentity Class(string name, string space = "Sample") =>
        CliTypeIdentity.Named(Assembly, space, name, false);

    public static CliTypeIdentity Struct(string name, string space = "Sample") =>
        CliTypeIdentity.Named(Assembly, space, name, true);

    public static CliTypeIdentity Task() => Class("Task", "System.Threading.Tasks");

    public static CliTypeIdentity TaskOf(CliTypeIdentity result) =>
        CliTypeIdentity.GenericInstantiation(Class("Task`1", "System.Threading.Tasks"), [result]);

    public static CliTypeIdentity ValueTask() => Struct("ValueTask", "System.Threading.Tasks");

    public static CliTypeIdentity ValueTaskOf(CliTypeIdentity result) =>
        CliTypeIdentity.GenericInstantiation(Struct("ValueTask`1", "System.Threading.Tasks"), [result]);

    public static MethodInstanceModel Method(string name, CliTypeIdentity? returns = null,
        ImmutableArray<CliTypeIdentity> parameters = default, bool isStatic = true, bool isVirtual = false,
        CliTypeIdentity? declaring = null, int token = 0x06000001)
    {
        var signature = new MethodSignatureModel(returns ?? Nothing, parameters.IsDefault ? [] : parameters);
        var definition = new MethodDefinitionModel(Key(token), Key(0x02000001), name, isStatic, signature, 1)
        {
            IsVirtual = isVirtual,
        };
        return new(definition, declaring ?? Class("Owner"), [], signature);
    }

    public static MethodInstanceModel With(MethodInstanceModel method, Func<MethodDefinitionModel, MethodDefinitionModel> change) =>
        new(change(method.Definition), method.DeclaringType, method.MethodArguments, method.Signature);

    public static FieldInstanceModel Field(string name, CliTypeIdentity type, int token = 0x04000001) =>
        new(new FieldDefinitionModel(Key(token), Key(0x02000001), name, type.StackKind, false), Class("Holder"), type);

    public static CilMethodBody Body(ImmutableArray<CilInstruction> instructions, params CilExceptionRegion[] regions) =>
        new(Method("Source").Definition, 4, [], instructions) { ExceptionRegions = [.. regions] };

    // One instruction per operation, at offsets 0, 1, 2, ...
    public static CilMethodBody Body(params (CilOperation Operation, CilOperand? Operand)[] steps) =>
        Body([.. steps.Select((step, offset) => new CilInstruction(offset, offset + 1, step.Operation,
            step.Operand ?? new CilOperand.None()))]);

    public static CilExceptionRegion Region(CilExceptionRegionKind kind, int tryOffset, int tryLength, int handler,
        int handlerLength, int? filter = null) =>
        new(kind, tryOffset, tryLength, handler, handlerLength, null, filter);

    public static RuntimeAsyncSite Site(int number, int offset, params CliTypeIdentity[] spills) =>
        new(number, offset, Method("Await", parameters: [Task()]), Task(), false, [.. spills]);

    public static RuntimeAsyncLocals Locals(bool hasResult = false) => new(
        new(Integer), new(Integer), new(Field("Made", Integer)), new(Class("Execution")), new(Integer),
        new(Class("Synchronization")), new(Task()), new(Integer), new(Integer), new(Class("Exception")), new(Task()),
        hasResult ? new(Integer) : null);

    // The names Text gives the locals.
    public static (object, string)[] Names(RuntimeAsyncLocals locals, params (object, string)[] more) =>
    [
        (locals.Mode, "mode"), (locals.Direct, "direct"), (locals.Execution, "execution"), (locals.Token, "token"),
        (locals.Synchronization, "synchronization"), (locals.Returned, "returned"), (locals.State, "state"),
        (locals.Suspending, "suspending"), (locals.Exception, "exception"), (locals.Faulted, "faulted"), .. more,
    ];

    public static RuntimeAsyncMethod Lowered(bool isVirtual = false, CliTypeIdentity? result = null,
        bool isValueTask = false)
    {
        var returns = isValueTask ? result is null ? ValueTask() : ValueTaskOf(result) : result is null ? Task() : TaskOf(result);
        var method = Method("Run", returns, isVirtual: isVirtual);
        var shape = isValueTask
            ? result is null ? RuntimeAsyncAwaits.ResultShape.ValueTask : RuntimeAsyncAwaits.ResultShape.ValueTaskOfResult
            : result is null ? RuntimeAsyncAwaits.ResultShape.Task : RuntimeAsyncAwaits.ResultShape.TaskOfResult;
        return new(method, method, method, returns, shape, result, []);
    }

    public static RuntimeAsyncEntries Entries() => new(new(), null, new Dictionary<int, RuntimeAsyncPoint>(),
        new Dictionary<CilBodyLabel, (CilBodyLabel Label, int Start, int End)>(ReferenceEqualityComparer.Instance),
        new Dictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>>(), new Dictionary<int, CilBodyLabel>());

    public static RuntimeAsyncRoutes Routes(ImmutableArray<RuntimeAsyncSite> sites = default,
        ImmutableArray<RuntimeAsyncPoint> points = default, IReadOnlyList<IReadOnlyList<int>>? chains = null,
        Dictionary<RuntimeAsyncPoint, IReadOnlyList<(int Site, int Position)>>? held = null) =>
        new(sites.IsDefault ? [] : sites, points.IsDefault ? [] : points, chains ?? [], held ?? [],
            new Dictionary<int, CilBodyLabel>());

    public static RuntimeAsyncDispatchPlan Dispatch() =>
        new(Entries(), Routes(), new Dictionary<int, RuntimeAsyncHandlerSkip>(), new HashSet<int>());

    public static RuntimeAsyncCallOffsets Calls(int[]? direct = null, int[]? virtualCalls = null, int[]? dropped = null,
        int[]? clearsDirect = null) => new(new HashSet<int>(direct ?? []), new HashSet<int>(virtualCalls ?? []),
        new HashSet<int>(dropped ?? []), new HashSet<int>(clearsDirect ?? []));

    public static RuntimeAsyncRewriteRequest Request()
    {
        var body = Body((CilOperation.Nop, null), (CilOperation.Return, null));
        return new(body, CilBodyDrafts.Read(body), Lowered(), Locals(), new RuntimeAsyncExits(),
            new([], new Dictionary<int, RuntimeAsyncSite>()), new Dictionary<int, RuntimeAsyncSite>(), null, null, Calls(),
            Dispatch());
    }

    // Each element as one line; labels and locals by the given names, else numbered in the order they appear.
    public static string[] Text(IEnumerable<CilBodyElement> elements, params (object Item, string Name)[] names)
    {
        var known = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        foreach (var (item, name) in names) known.Add(item, name);
        var next = 0;
        string Name(object item)
        {
            if (!known.TryGetValue(item, out var name)) known.Add(item, name = $"#{++next}");
            return name;
        }
        return [.. elements.Select(element => element switch
        {
            CilBodyElement.Instruction instruction => $"{instruction.Operation}{Operand(instruction.Operand)}",
            CilBodyElement.LocalInstruction local => $"{local.Operation} {Name(local.Local)}",
            CilBodyElement.Branch branch => $"{branch.Operation} {Name(branch.Target)}",
            CilBodyElement.Mark mark => $"Mark {Name(mark.Label)}",
            _ => element.GetType().Name,
        })];
    }

    private static string Operand(CilOperand operand) => operand switch
    {
        CilOperand.None => "",
        CilOperand.MethodInstance method => $" {method.Value.Definition.Name}",
        CilOperand.FieldInstance field => $" {field.Value.Definition.Name}",
        CilOperand.TypeIdentity type => $" {type.Value.FullName}",
        CilOperand.ConstantI4 constant => $" {constant.Value}",
        CilOperand.Index index => $" {index.Value}",
        _ => $" {operand.GetType().Name}",
    };
}
