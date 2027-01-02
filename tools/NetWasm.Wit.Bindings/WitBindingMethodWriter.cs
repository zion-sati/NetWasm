// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using NetWasm.Compiler.Core;
using NetWasm.Wit.Bindings.Aliases;
using NetWasm.Wit.Bindings.Cancellation;
using NetWasm.Wit.Bindings.FlatSlots;

namespace NetWasm.Wit.Bindings;

public abstract class WitBindingMethodSectionBase(
    IWitCanonicalTypeResolver types,
    ICanonicalAbiTypeFlattener flattener,
    ICanonicalAbiMemoryLayoutPlanner layouts,
    IWitBindingFunctionModelBuilder models,
    IWitBindingSyntaxFormatter syntax,
    IWitFlatSlotCoercionFormatter slotCoercions,
    IWitSentHandleFinder sentHandles)
{
    private readonly IWitCanonicalTypeResolver _types = types ??
        throw new ArgumentNullException(nameof(types));
    private readonly ICanonicalAbiTypeFlattener _flattener = flattener ??
        throw new ArgumentNullException(nameof(flattener));
    private readonly ICanonicalAbiMemoryLayoutPlanner _layouts = layouts ??
        throw new ArgumentNullException(nameof(layouts));
    private readonly IWitBindingFunctionModelBuilder _models = models ??
        throw new ArgumentNullException(nameof(models));
    private readonly IWitBindingSyntaxFormatter _syntax = syntax ??
        throw new ArgumentNullException(nameof(syntax));
    private readonly IWitFlatSlotCoercionFormatter _slotCoercions = slotCoercions ??
        throw new ArgumentNullException(nameof(slotCoercions));
    private readonly IWitSentHandleFinder _sentHandles = sentHandles ??
        throw new ArgumentNullException(nameof(sentHandles));

    protected void WriteImports(
        CodeWriter writer,
        WitDocument document,
        WitWorld world,
        IReadOnlyList<IWitImportCancellation> asyncMethods)
    {
        // Each interface's class is named for the world's name for it, then by
        // its package as well when that collides; the world's own functions
        // share one class, as its exports do.
        var functions = world.Imports.Where(static item => item.Function is not null).Select(static item => item.Function!).ToArray();
        var worldClass = Identifier(world.Name) + "Imports";
        var declarations = world.Imports.Where(static item => item.InterfaceId is not null).Select(item =>
        {
            var definition = document.Interfaces[item.InterfaceId!.Value];
            var name = Identifier(WitBindingNames.Short(item, definition));
            return (item.Name, new[] { name + "Imports", Identifier(WitBindingNames.Qualifier(item, definition, world)) + name + "Imports" });
        }).ToList();
        if (functions.Length != 0) declarations.Add((string.Empty, [worldClass]));
        var classes = WitBindingNames.Assign(declarations, "imported interfaces");
        foreach (var item in world.Imports)
        {
            if (item.InterfaceId is int interfaceId)
            {
                WriteImportClass(writer, document, classes[item.Name], item.Name, document.Interfaces[interfaceId].Functions, asyncMethods);
            }
        }
        if (functions.Length != 0)
        {
            WriteImportClass(writer, document, worldClass, string.Empty, functions, asyncMethods);
        }
    }

    private string Identifier(string value) => _syntax.Format(new WitBindingSyntaxRequest.Identifier(value));

    private void WriteImportClass(
        CodeWriter writer,
        WitDocument document,
        string className,
        string interfaceName,
        IEnumerable<WitFunction> functions,
        IReadOnlyList<IWitImportCancellation> asyncMethods)
    {
        writer.Line($"public static partial class {className}");
        writer.Line("{");
        writer.Indent();
        // A function whose name collides with another's, such as two resources' static create,
        // is qualified by its resource.
        var imported = functions.ToArray();
        var names = WitBindingNames.Assign(
            [.. imported.Select(function => (Key: function.Name, Candidates: Candidates(function, [])))],
            "imported functions");
        foreach (var function in imported)
        {
            WriteImport(writer, document, interfaceName, function, names[function.Name], asyncMethods);
            writer.Line();
        }
        writer.Unindent();
        writer.Line("}");
        writer.Line();
    }

    private void WriteImport(
        CodeWriter writer,
        WitDocument document,
        string interfaceName,
        WitFunction function,
        string methodName,
        IReadOnlyList<IWitImportCancellation> asyncMethods)
    {
        function = TransparentAliases.Resolve(document, function);
        // An async func is lowered with `async`: the call returns a subtask status, the method
        // awaits the subtask and then lifts the result the callee wrote through its pointer.
        var asynchronous = function.Kind.Name.StartsWith("async", StringComparison.Ordinal);
        var model = Model(
            document,
            interfaceName,
            function,
            asynchronous ? CanonicalAbiDirection.AsyncLoweredImport : CanonicalAbiDirection.LoweredImport);
        var helperMethodName = _syntax.Format(new WitBindingSyntaxRequest.QualifiedFunctionName(interfaceName, function.Name));
        var returnType = _syntax.Format(new WitBindingSyntaxRequest.ReturnType(document, function));
        var declaredReturnType = !asynchronous
            ? returnType
            : function.Result is null
                ? "async global::System.Threading.Tasks.Task"
                : $"async global::System.Threading.Tasks.Task<{returnType}>";
        var parameters = _syntax.Format(new WitBindingSyntaxRequest.Parameters(document, function));
        if (asynchronous)
        {
            var token = WitBindingNames.Vacant("cancellationToken", [.. function.Parameters.Select(parameter =>
                _syntax.Format(new WitBindingSyntaxRequest.Variable(parameter.Name)))]);
            var sendsHandles = model.Function.Parameters.Any(parameter => _sentHandles.Finds(parameter.Type));
            foreach (var method in asyncMethods)
            {
                var sent = sendsHandles ? method.Sent : null;
                WriteMethod(method.AddParameter(parameters, token), method.Begin(sent, token), sent,
                    call => method.Await(call, sent, token));
            }
        }
        else
        {
            WriteMethod(parameters, [], sent: null, static call => call);
        }
        writer.Line(asynchronous
            ? $"[ComponentBuiltIn(\"{(interfaceName.Length == 0 ? "$root" : interfaceName)}\", \"[async-lower]{function.Name}\")]"
            : WitAttributeSyntax.Format("WitImport", interfaceName, function.Name));
        writer.Line($"private static extern {RawType(model.Signature.Result)} __Canonical{helperMethodName}({RawParameters(model.Signature)});");

        void WriteMethod(
            string declaredParameters, IReadOnlyList<string> begin, string? sent, Func<string, string> complete)
        {
            writer.Line($"public static {declaredReturnType} {methodName}({declaredParameters})");
            writer.Line("{");
            writer.Indent();
            foreach (var statement in begin)
            {
                writer.Line(statement);
            }
            WriteLoweredCall(writer, document, function, model, $"__Canonical{helperMethodName}", returnType, sent, complete);
            writer.Unindent();
            writer.Line("}");
            writer.Line();
        }
    }

    // Lowers the function's parameters, calls the core function and lifts its result: the body
    // of an import binding, and of an async export's task.return with its result as parameter.
    private void WriteLoweredCall(
        CodeWriter writer,
        WitDocument document,
        WitFunction function,
        WitBindingFunctionModel model,
        string callee,
        string returnType,
        string? sent,
        Func<string, string> complete)
    {
        var lowerings = function.Parameters.Select((parameter, index) =>
            LowerParameter(document, parameter, index, sent)).ToArray();
        foreach (var lowering in lowerings)
        {
            foreach (var declaration in lowering.Declarations)
            {
                writer.Line(declaration);
            }
        }
        var hasCleanup = lowerings.Any(lowering => lowering.Cleanup.Length != 0);
        if (function.Result is not null)
        {
            writer.Line($"{returnType} __managedResult = default!;");
        }
        if (hasCleanup)
        {
            writer.Line("try");
            writer.Line("{");
            writer.Indent();
        }
        foreach (var lowering in lowerings)
        {
            foreach (var statement in lowering.Setup)
            {
                writer.Line(statement);
            }
        }
        foreach (var statement in lowerings.SelectMany(static lowering => lowering.Transfer))
        {
            writer.Line(statement);
        }

        var flatArguments = lowerings.SelectMany(lowering => lowering.FlatExpressions)
            .ToArray();
        string callArguments;
        if (model.Signature.IndirectParameters)
        {
            var parameters = ParameterRecord(model.Function);
            writer.Line($"var __parameterBlock = CanonicalAbi.Allocate({Size(parameters)}, {Alignment(parameters)});");
            writer.Line("try");
            writer.Line("{");
            writer.Indent();
            WriteParameterBlock(writer, document, function, model.Function, lowerings,
                "__parameterBlock");
            callArguments = "__parameterBlock";
        }
        else
        {
            callArguments = string.Join(", ", flatArguments);
        }

        if (model.Signature.IndirectResult)
        {
            var resultType = model.Function.Result!;
            writer.Line($"var __canonicalResult = CanonicalAbi.Allocate({Size(resultType)}, {Alignment(resultType)});");
            writer.Line("var __canonicalResultInitialized = false;");
            writer.Line("try");
            writer.Line("{");
            writer.Indent();
            callArguments = callArguments.Length == 0
                ? "__canonicalResult"
                : callArguments + ", __canonicalResult";
        }

        var call = complete($"{callee}({callArguments})");
        if (function.Result is null)
        {
            writer.Line(call + ";");
        }
        else if (model.Signature.IndirectResult)
        {
            writer.Line(call + ";");
            writer.Line("__canonicalResultInitialized = true;");
            WriteLiftImportResult(writer, document, function.Result,
                model.Signature, "__canonicalResult", "__managedResult");
        }
        else
        {
            writer.Line("var __canonicalResult = " + call + ";");
            WriteLiftImportResult(writer, document, function.Result,
                model.Signature, "__canonicalResult", "__managedResult");
        }
        if (model.Signature.IndirectResult)
        {
            writer.Unindent();
            writer.Line("}");
            writer.Line("finally");
            writer.Line("{");
            writer.Indent();
            writer.Line("if (__canonicalResultInitialized)");
            writer.Line("{");
            writer.Indent();
            WriteFreeResultMemory(writer, document, function.Result!, "__canonicalResult");
            writer.Unindent();
            writer.Line("}");
            writer.Line("else");
            writer.Line("{");
            writer.Indent();
            writer.Line("CanonicalAbi.Free(__canonicalResult);");
            writer.Unindent();
            writer.Line("}");
            writer.Unindent();
            writer.Line("}");
        }
        if (model.Signature.IndirectParameters)
        {
            writer.Unindent();
            writer.Line("}");
            writer.Line("finally");
            writer.Line("{");
            writer.Indent();
            writer.Line("CanonicalAbi.Free(__parameterBlock);");
            writer.Unindent();
            writer.Line("}");
        }
        if (hasCleanup)
        {
            writer.Unindent();
            writer.Line("}");
            writer.Line("finally");
            writer.Line("{");
            writer.Indent();
            foreach (var statement in lowerings
                         .SelectMany(lowering => lowering.Cleanup)
                         .Reverse())
            {
                writer.Line(statement);
            }
            writer.Unindent();
            writer.Line("}");
        }
        if (function.Result is not null)
        {
            writer.Line("return __managedResult;");
        }
    }

    protected void WriteExports(
        CodeWriter writer,
        WitDocument document,
        WitWorld world)
    {
        // Every export is a method of one class: one whose name collides with
        // another's is qualified by its resource, then its interface, then the
        // interface's package.
        var exports = world.Exports.SelectMany(item => item.Function is { } function
                ? [(Interface: string.Empty, Function: function, Owners: Array.Empty<string>())]
                : document.Interfaces[item.InterfaceId!.Value] is var definition
                    ? definition.Functions.Select(function => (Interface: item.Name, Function: function, Owners: new[]
                    {
                        Identifier(WitBindingNames.Short(item, definition)),
                        Identifier(WitBindingNames.Qualifier(item, definition, world)),
                    }))
                    : [])
            .ToArray();
        var methods = WitBindingNames.Assign(
            [.. exports.Select(export => (Key: $"{export.Interface}#{export.Function.Name}", Candidates: Candidates(export.Function, export.Owners)))],
            "exported functions");
        writer.Line($"public static partial class {Identifier(world.Name)}Exports");
        writer.Line("{");
        writer.Indent();
        foreach (var export in exports)
        {
            if (export.Function.Kind.Name.StartsWith("async", StringComparison.Ordinal))
            {
                WriteAsyncExport(writer, document, export.Interface, export.Function, methods[$"{export.Interface}#{export.Function.Name}"]);
            }
            else
            {
                WriteExport(writer, document, export.Interface, export.Function, methods[$"{export.Interface}#{export.Function.Name}"]);
            }
            writer.Line();
        }
        writer.Unindent();
        writer.Line("}");
    }

    // A method's name, then qualified by its resource, if any, and by each
    // owner in turn.
    private string[] Candidates(WitFunction function, string[] owners)
    {
        var name = _syntax.Format(new WitBindingSyntaxRequest.FunctionName(function.Name));
        var candidates = new List<string> { name };
        var close = function.Name.IndexOf(']', StringComparison.Ordinal);
        var dot = function.Name.IndexOf('.', StringComparison.Ordinal);
        if (close >= 0 && dot > close)
        {
            name = Identifier(function.Name[(close + 1)..dot]) + name;
            candidates.Add(name);
        }
        foreach (var owner in owners)
        {
            name = owner + name;
            candidates.Add(name);
        }
        return [.. candidates];
    }

    private void WriteExport(
        CodeWriter writer,
        WitDocument document,
        string interfaceName,
        WitFunction function,
        string methodName)
    {
        function = TransparentAliases.Resolve(document, function);
        var model = Model(
            document,
            interfaceName,
            function,
            CanonicalAbiDirection.LiftedExport);
        var helperMethodName = _syntax.Format(new WitBindingSyntaxRequest.QualifiedFunctionName(interfaceName, function.Name));
        writer.Line($"public static partial {_syntax.Format(new WitBindingSyntaxRequest.ReturnType(document, function))} {methodName}({_syntax.Format(new WitBindingSyntaxRequest.Parameters(document, function))});");
        writer.Line();
        writer.Line(WitAttributeSyntax.Format("WitExport", interfaceName, function.Name));
        writer.Line($"private static {RawType(model.Signature.Result)} __Canonical{helperMethodName}({RawParameters(model.Signature)})");
        writer.Line("{");
        writer.Indent();
        // A synchronous export may not block before it returns: a blocking wait throws.
        writer.Line("using var __synchronous = CanonicalAbi.EnterSynchronousExport();");

        var lifted = LiftExportParameters(
            writer,
            document,
            function,
            model.Function,
            model.Signature);
        var hasCleanup = lifted.Cleanup.Length != 0;
        if (hasCleanup)
        {
            writer.Line("try");
            writer.Line("{");
            writer.Indent();
        }
        var call = $"{methodName}({string.Join(", ", lifted.Arguments)})";
        if (function.Result is null)
        {
            writer.Line(call + ";");
        }
        else
        {
            writer.Line("var __managedResult = " + call + ";");
            WriteLowerExportResult(
                writer,
                document,
                function.Result,
                model.Signature,
                "__managedResult");
        }
        if (hasCleanup)
        {
            writer.Unindent();
            writer.Line("}");
            writer.Line("finally");
            writer.Line("{");
            writer.Indent();
            foreach (var statement in lifted.Cleanup.Reverse())
            {
                writer.Line(statement);
            }
            writer.Unindent();
            writer.Line("}");
        }
        writer.Unindent();
        writer.Line("}");
        writer.Line();
        writer.Line(WitAttributeSyntax.Format("WitPostReturn", interfaceName, function.Name));
        writer.Line($"private static void __Canonical{helperMethodName}Post({PostReturnParameter(model.Signature)})");
        writer.Line("{");
        writer.Indent();
        WritePostReturn(writer, document, function.Result, model.Signature);
        writer.Unindent();
        writer.Line("}");
    }

    // An async func export is lifted with a callback: its start lifts the parameters, calls the
    // Task-returning method and hands the task to the event loop; once the task completes, its
    // result is lowered into task.return, and the callback delivers each event meanwhile.
    private void WriteAsyncExport(
        CodeWriter writer,
        WitDocument document,
        string interfaceName,
        WitFunction function,
        string methodName)
    {
        function = TransparentAliases.Resolve(document, function);
        var model = Model(document, interfaceName, function, CanonicalAbiDirection.LiftedExport);
        var helperMethodName = _syntax.Format(new WitBindingSyntaxRequest.QualifiedFunctionName(interfaceName, function.Name));
        var resultType = function.Result is null
            ? null
            : _syntax.Format(new WitBindingSyntaxRequest.ReturnType(document, function));
        var taskType = resultType is null
            ? "global::System.Threading.Tasks.Task"
            : $"global::System.Threading.Tasks.Task<{resultType}>";
        var qualified = interfaceName.Length == 0 ? function.Name : $"{interfaceName}#{function.Name}";
        writer.Line($"public static partial {taskType} {methodName}({_syntax.Format(new WitBindingSyntaxRequest.Parameters(document, function))});");
        writer.Line();
        writer.Line($"[ComponentExport(\"[async-lift]{qualified}\")]");
        writer.Line($"private static int __Canonical{helperMethodName}({RawParameters(model.Signature)})");
        writer.Line("{");
        writer.Indent();
        var lifted = LiftExportParameters(writer, document, function, model.Function, model.Signature);
        if (lifted.Cleanup.Length != 0)
        {
            writer.Line("try");
            writer.Line("{");
            writer.Indent();
        }
        writer.Line($"return CanonicalAbi.StartExportTask({methodName}({string.Join(", ", lifted.Arguments)}), __Return{helperMethodName});");
        if (lifted.Cleanup.Length != 0)
        {
            writer.Unindent();
            writer.Line("}");
            writer.Line("finally");
            writer.Line("{");
            writer.Indent();
            foreach (var statement in lifted.Cleanup.Reverse())
            {
                writer.Line(statement);
            }
            writer.Unindent();
            writer.Line("}");
        }
        writer.Unindent();
        writer.Line("}");
        writer.Line();

        // task.return takes the result as its parameters, lowered as an import's would be.
        var taskReturn = new WitFunction(
            function.Name,
            function.Result is null ? [] : [new WitParameter("result", function.Result)],
            null,
            new WitFunctionKind("freestanding"));
        var returnModel = Model(document, interfaceName, taskReturn, CanonicalAbiDirection.LoweredImport);
        writer.Line($"private static void __Return{helperMethodName}(global::System.Threading.Tasks.Task __task)");
        writer.Line("{");
        writer.Indent();
        writer.Line(resultType is null
            ? "__task.GetAwaiter().GetResult();"
            : $"var {_syntax.Format(new WitBindingSyntaxRequest.Variable("result"))} = (({taskType})__task).GetAwaiter().GetResult();");
        WriteLoweredCall(writer, document, taskReturn, returnModel, $"__TaskReturn{helperMethodName}", "void", sent: null, static call => call);
        writer.Unindent();
        writer.Line("}");
        writer.Line();
        writer.Line($"[ComponentBuiltIn(\"[export]{(interfaceName.Length == 0 ? "$root" : interfaceName)}\", \"[task-return]{function.Name}\")]");
        writer.Line($"private static extern void __TaskReturn{helperMethodName}({RawParameters(returnModel.Signature)});");
        writer.Line();
        writer.Line($"[ComponentExport(\"[callback][async-lift]{qualified}\")]");
        writer.Line($"private static int __Callback{helperMethodName}(int eventCode, int waitable, int payload) =>");
        writer.Line("    CanonicalAbi.DeliverExportEvent(eventCode, waitable, payload);");
    }

    private ParameterLowering LowerParameter(
        WitDocument document,
        WitParameter parameter,
        int index,
        string? sent)
    {
        var high = _syntax.Format(new WitBindingSyntaxRequest.Variable(parameter.Name));
        var type = _types.Resolve(document, parameter.Type);
        var prefix = $"__p{index}";
        if (type.Kind is CanonicalAbiTypeKind.OwnedResource or
            CanonicalAbiTypeKind.BorrowedResource)
        {
            var transfersOwnership = type.Kind == CanonicalAbiTypeKind.OwnedResource;
            return new(
                [],
                transfersOwnership
                    ? [$"var {prefix}Handle = unchecked((int){high}.RawHandle);"]
                    : [],
                [transfersOwnership
                    ? $"{prefix}Handle"
                    : $"unchecked((int){high}.RawHandle)"],
                [],
                transfersOwnership ? TransferResource() : []);
        }
        var flat = LowerFlat(document, parameter.Type, high, prefix, exportBoundary: false, sent);
        return new(flat.Declarations, flat.Setup, flat.Values, flat.Cleanup, []);

        ImmutableArray<string> TransferResource()
        {
            var invalidate = $"{high}.Invalidate();";
            var name = _syntax.Format(new WitBindingSyntaxRequest.TypeName(document, parameter.Type));
            return sent is null
                ? [invalidate]
                : [invalidate, $"{sent}.Add({prefix}Handle, static dropped => new {name}(unchecked((uint)dropped), true).Dispose());"];
        }
    }

    private void WriteLiftImportResult(
        CodeWriter writer,
        WitDocument document,
        WitTypeReference result,
        CanonicalAbiCoreSignature signature,
        string canonical,
        string destination)
    {
        if (!signature.IndirectResult)
        {
            writer.Line($"{destination} = {LiftFlat(document, result, [canonical], exportResource: false)};");
            return;
        }
        writer.Line($"{destination} = {LiftFromMemory(document, result, canonical)};");
    }

    private LiftedParameters LiftExportParameters(
        CodeWriter writer,
        WitDocument document,
        WitFunction witFunction,
        CanonicalAbiFunction function,
        CanonicalAbiCoreSignature signature)
    {
        var arguments = ImmutableArray.CreateBuilder<string>();
        var cleanup = ImmutableArray.CreateBuilder<string>();
        var flatIndex = 0;
        CanonicalAbiMemoryLayout? parameterLayout32 = null;
        CanonicalAbiMemoryLayout? parameterLayout64 = null;
        if (signature.IndirectParameters)
        {
            var parameterRecord = ParameterRecord(function);
            parameterLayout32 = _layouts.Plan(parameterRecord, WasmTarget.Wasm32);
            parameterLayout64 = _layouts.Plan(parameterRecord, WasmTarget.Wasm64);
        }
        for (var index = 0; index < function.Parameters.Length; index++)
        {
            var parameter = function.Parameters[index];
            var sourceReference = witFunction.Parameters[index].Type;
            string expression;
            if (signature.IndirectParameters)
            {
                var offset = Width(
                    parameterLayout32!.Fields[index].Offset,
                    parameterLayout64!.Fields[index].Offset);
                expression = LiftFromMemory(
                    document,
                    sourceReference,
                    Add("__parameters", offset),
                    exportResource: true);
            }
            else
            {
                var count = _flattener.Flatten(parameter.Type).Length;
                var values = Enumerable.Range(flatIndex, count)
                    .Select(slot => $"__f{slot}")
                    .ToArray();
                expression = LiftFlat(
                    document,
                    sourceReference,
                    values,
                    exportResource: true);
                flatIndex += count;
            }
            var name = $"__managed{index}";
            writer.Line($"var {name} = {expression};");
            arguments.Add(name);
            if (parameter.Type.Kind == CanonicalAbiTypeKind.BorrowedResource)
            {
                cleanup.Add(name + ".Invalidate();");
            }
        }
        return new(arguments.ToImmutable(), cleanup.ToImmutable());
    }

    private void WriteLowerExportResult(
        CodeWriter writer,
        WitDocument document,
        WitTypeReference result,
        CanonicalAbiCoreSignature signature,
        string value)
    {
        if (!signature.IndirectResult)
        {
            // A result that fits one flat value holds no string or list, so
            // it leaves nothing to clean up.
            var lowering = LowerFlat(document, result, value, "__flat", exportBoundary: true, sent: null);
            foreach (var line in lowering.Declarations.Concat(lowering.Setup))
            {
                writer.Line(line);
            }
            writer.Line("return " + lowering.Values.Single() + ";");
            return;
        }

        var type = _types.Resolve(document, result);
        if (result is WitTypeReference.Primitive { Name: "string" })
        {
            writer.Line("var __value = CanonicalAbi.LowerString(" + value + ");");
            writer.Line("var __result = CanonicalAbi.Allocate((nuint)(UIntPtr.Size * 2), (nuint)UIntPtr.Size);");
            writer.Line("CanonicalAbi.WriteAddress(__result, 0, __value.Address);");
            writer.Line("CanonicalAbi.WriteAddress(__result, (nuint)UIntPtr.Size, __value.Length);");
            writer.Line("return __result;");
            return;
        }
        var defined = (WitTypeReference.Defined)result;
        if (type.Kind == CanonicalAbiTypeKind.List)
        {
            writer.Line($"var __value = __CanonicalMarshalling.LowerType{defined.Id}({value}, true);");
            writer.Line("var __result = CanonicalAbi.Allocate((nuint)(UIntPtr.Size * 2), (nuint)UIntPtr.Size);");
            writer.Line("CanonicalAbi.WriteAddress(__result, 0, __value.Address);");
            writer.Line("CanonicalAbi.WriteAddress(__result, (nuint)UIntPtr.Size, __value.Length);");
            writer.Line("return __result;");
            return;
        }
        writer.Line($"return __CanonicalMarshalling.LowerType{defined.Id}({value}, true).Address;");
    }

    private void WritePostReturn(
        CodeWriter writer,
        WitDocument document,
        WitTypeReference? result,
        CanonicalAbiCoreSignature signature)
    {
        if (result is null || !signature.IndirectResult)
        {
            return;
        }
        WriteFreeResultMemory(writer, document, result, "__result");
    }

    private void WriteFreeResultMemory(
        CodeWriter writer,
        WitDocument document,
        WitTypeReference result,
        string address)
    {
        var type = _types.Resolve(document, result);
        if (result is WitTypeReference.Primitive { Name: "string" })
        {
            writer.Line($"CanonicalAbi.Free(CanonicalAbi.ReadAddress({address}, 0));");
            writer.Line($"CanonicalAbi.Free({address});");
            return;
        }
        // An async-lowered call writes even a scalar or a stream or future handle through its
        // result pointer; the value owns nothing more.
        if (result is WitTypeReference.Primitive ||
            type.Kind is CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future)
        {
            writer.Line($"CanonicalAbi.Free({address});");
            return;
        }
        var defined = (WitTypeReference.Defined)result;
        if (type.Kind == CanonicalAbiTypeKind.List)
        {
            writer.Line($"__CanonicalMarshalling.FreeType{defined.Id}(CanonicalAbi.ReadAddress({address}, 0), CanonicalAbi.ReadAddress({address}, (nuint)UIntPtr.Size));");
            writer.Line($"CanonicalAbi.Free({address});");
            return;
        }
        writer.Line($"__CanonicalMarshalling.FreeType{defined.Id}({address});");
    }

    // A WIT value lifted from its flat values with nothing in between, as the
    // canonical ABI's lift_flat does: a record or variant is built from the
    // values themselves. Strings and lists live in the memory their two flat
    // values point at, and lift from there.
    private string LiftFlat(
        WitDocument document,
        WitTypeReference reference,
        string[] values,
        bool exportResource)
    {
        reference = TransparentAliases.Resolve(document, reference);
        if (reference is WitTypeReference.Primitive primitive)
        {
            return primitive.Name == "string"
                ? $"CanonicalAbi.LiftString({values[0]}, {values[1]})"
                : LiftPrimitive(primitive.Name, values[0]);
        }
        var type = _types.Resolve(document, reference);
        var typeName = _syntax.Format(new WitBindingSyntaxRequest.TypeName(document, reference));
        var id = ((WitTypeReference.Defined)reference).Id;
        if (type.Kind is CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future)
        {
            return $"__WitIntrinsics.{IntrinsicsClass(type.Kind, id)}.Lift({values[0]})";
        }
        if (type.Kind is CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.BorrowedResource)
        {
            var owns = type.Kind == CanonicalAbiTypeKind.OwnedResource ? "true" : "false";
            return exportResource
                ? $"{typeName}.LiftExport(unchecked((uint){values[0]}), {owns})"
                : $"new {typeName}(unchecked((uint){values[0]}), {owns})";
        }
        var kind = document.Types[id].Kind.EnumerateObject().Single();
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.List:
                return $"__CanonicalMarshalling.LiftType{id}({values[0]}, {values[1]}, {(exportResource ? "true" : "false")})";
            case CanonicalAbiTypeKind.Enum:
                return $"({typeName})CanonicalAbi.LiftDiscriminant({values[0]}, {kind.Value.GetProperty("cases").GetArrayLength()})";
            case CanonicalAbiTypeKind.Flags:
                return LiftFlagsFlat(typeName, kind.Value.GetProperty("flags").GetArrayLength(), values);
            case CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple:
                var fields = AggregateFields(document, reference);
                var arguments = new List<string>(fields.Length);
                var next = 0;
                foreach (var field in fields)
                {
                    var width = _flattener.Flatten(_types.Resolve(document, field)).Length;
                    arguments.Add(LiftFlat(document, field, [.. values.Skip(next).Take(width)], exportResource));
                    next += width;
                }
                var joinedArguments = string.Join(", ", arguments);
                return type.Kind == CanonicalAbiTypeKind.Tuple && fields.Length >= 2
                    ? $"({joinedArguments})"
                    : $"new {typeName}({joinedArguments})";
        }
        // An option, result or variant: the discriminant, then the case's
        // values, each taken from the joined slot that carries it.
        var tag = $"CanonicalAbi.LiftDiscriminant({values[0]}, {VariantCases(type).Length})";
        var payloads = VariantCasePayloads(document, reference, type, values, exportResource);
        var variantNames = type.Kind == CanonicalAbiTypeKind.Variant
        ? WitGeneratedMemberNames.ForVariant(
            typeName,
            kind.Value.GetProperty("cases").EnumerateArray()
                .Select(item => (
                    Name: item.GetProperty("name").GetString()!,
                    HasPayload: item.GetProperty("type").ValueKind != JsonValueKind.Null))
                .ToArray(),
            Identifier)
        : null;
        return type.Kind switch
        {
            CanonicalAbiTypeKind.Option => $"{tag} == 0 ? {typeName}.None : new {typeName}({payloads[1]})",
            CanonicalAbiTypeKind.Result =>
                $"{tag} == 0 ? {typeName}.FromOk({payloads[0] ?? "default"}) : {typeName}.FromError({payloads[1] ?? "default"})",
            _ => $"{tag} switch {{ {string.Join(", ",
                kind.Value.GetProperty("cases").EnumerateArray().Select((_, index) =>
                    $"{index} => {typeName}.{variantNames!.Factories[index]}({payloads[index]})"))}, " +
                "_ => throw new ArgumentException() }",
        };
    }

    // Each case's lifted payload, or null for a case without one.
    private string?[] VariantCasePayloads(
        WitDocument document,
        WitTypeReference reference,
        CanonicalAbiType type,
        string[] values,
        bool exportResource)
    {
        var joined = _flattener.Flatten(type);
        var cases = VariantCases(type);
        var references = VariantCaseReferences(document, reference);
        return [.. cases.Select((@case, index) => references[index] is not { } caseReference
            ? null
            : LiftFlat(document, caseReference, [.. _flattener.Flatten(@case.Type!).Select((caseKind, slot) =>
                _slotCoercions.Format(new WitFlatSlotCoercionRequest(values[slot + 1], joined[slot + 1], caseKind)))],
                exportResource))];
    }

    private static string LiftFlagsFlat(string typeName, int count, string[] values)
    {
        if (count <= 32)
        {
            return $"({typeName})CanonicalAbi.LiftFlagsWord(unchecked((uint){values[0]}), {count})";
        }
        if (count <= 64)
        {
            return $"({typeName})(unchecked((ulong)(uint){values[0]}) | (ulong)CanonicalAbi.LiftFlagsWord(unchecked((uint){values[1]}), {count - 32}) << 32)";
        }
        var words = values.Select((value, index) => index + 1 == values.Length && count % 32 != 0
            ? $"CanonicalAbi.LiftFlagsWord(unchecked((uint){value}), {count % 32})"
            : $"unchecked((uint){value})");
        return $"{typeName}.FromWords(new uint[] {{ {string.Join(", ", words)} }})";
    }

    // A WIT value lowered to its flat values with nothing in between, as the
    // canonical ABI's lower_flat does: a record contributes its fields' values
    // and a variant its discriminant and the slots its case sets, the others
    // left zero. Strings and lists still copy their contents into memory.
    private FlatLowering LowerFlat(
        WitDocument document,
        WitTypeReference reference,
        string value,
        string prefix,
        bool exportBoundary,
        string? sent)
    {
        reference = TransparentAliases.Resolve(document, reference);
        if (reference is WitTypeReference.Primitive primitive)
        {
            return primitive.Name == "string"
                ? new([$"CanonicalBuffer {prefix} = default;"], [$"{prefix} = CanonicalAbi.LowerString({value});"],
                    [$"{prefix}.Address", $"{prefix}.Length"], [$"{prefix}.Dispose();"])
                : new([], [], [LowerPrimitive(primitive.Name, value)], []);
        }
        var type = _types.Resolve(document, reference);
        var id = ((WitTypeReference.Defined)reference).Id;
        var scope = new WitLoweringScope(exportBoundary ? "true" : "false", sent);
        if (type.Kind is CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future)
        {
            return new([], [], [$"__WitIntrinsics.{IntrinsicsClass(type.Kind, id)}.Lower({scope.Transfer(value)})"], []);
        }
        if (type.Kind is CanonicalAbiTypeKind.OwnedResource or CanonicalAbiTypeKind.BorrowedResource)
        {
            var owns = type.Kind == CanonicalAbiTypeKind.OwnedResource ? scope.Transfer("true") : "false";
            return new([], [], [exportBoundary
                ? $"unchecked((int){value}.LowerExport())"
                : $"unchecked((int){value}.LowerImport({owns}))"], []);
        }
        var kind = document.Types[id].Kind.EnumerateObject().Single();
        switch (type.Kind)
        {
            case CanonicalAbiTypeKind.List:
                return new(
                    [$"CanonicalBuffer {prefix} = default;"],
                    [$"{prefix} = __CanonicalMarshalling.LowerType{id}({value}, {scope.Arguments(_sentHandles.Finds(type))});"],
                    [$"{prefix}.Address", $"{prefix}.Length"],
                    [$"if ({prefix}.Address != 0) __CanonicalMarshalling.FreeType{id}({prefix}.Address, {prefix}.Length);"]);
            case CanonicalAbiTypeKind.Enum:
                return new([], [], [$"(int){value}"], []);
            case CanonicalAbiTypeKind.Flags:
                return new([], [], LowerFlagsFlat(kind.Value.GetProperty("flags").GetArrayLength(), value), []);
            case CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple:
                var names = kind.Name == "record"
                    ? WitGeneratedMemberNames.ForRecord(
                        _syntax.Format(new WitBindingSyntaxRequest.TypeName(document, reference)),
                        kind.Value.GetProperty("fields").EnumerateArray()
                            .Select(field => field.GetProperty("name").GetString()!)
                            .ToArray(),
                        Identifier).Fields.ToArray()
                    : Enumerable.Range(1, kind.Value.GetProperty("types").GetArrayLength())
                        .Select(index => $"Item{index}")
                        .ToArray();
                return Concatenate([.. AggregateFields(document, reference).Select((field, index) =>
                    LowerFlat(document, field, $"{value}.{names[index]}", $"{prefix}_{index}", exportBoundary, sent))]);
        }
        return LowerVariantFlat(document, reference, type, kind, value, prefix, exportBoundary, sent);
    }

    // An option, result or variant sets its discriminant and its case's slots
    // in the arm that case takes, from locals declared before it.
    private FlatLowering LowerVariantFlat(
        WitDocument document,
        WitTypeReference reference,
        CanonicalAbiType type,
        JsonProperty kind,
        string value,
        string prefix,
        bool exportBoundary,
        string? sent)
    {
        var joined = _flattener.Flatten(type);
        var cases = VariantCases(type);
        var variantNames = type.Kind == CanonicalAbiTypeKind.Variant
            ? WitGeneratedMemberNames.ForVariant(
                _syntax.Format(new WitBindingSyntaxRequest.TypeName(document, reference)),
                kind.Value.GetProperty("cases").EnumerateArray()
                    .Select(item => (
                        Name: item.GetProperty("name").GetString()!,
                        HasPayload: item.GetProperty("type").ValueKind != JsonValueKind.Null))
                    .ToArray(),
                Identifier)
            : null;
        var references = VariantCaseReferences(document, reference);
        var declarations = ImmutableArray.CreateBuilder<string>();
        var cleanup = ImmutableArray.CreateBuilder<string>();
        declarations.AddRange(joined.Select((slot, index) => $"{RawType(slot)} {prefix}_{index} = default;"));
        var arms = new List<ImmutableArray<string>>(cases.Length);
        for (var index = 0; index < cases.Length; index++)
        {
            var arm = ImmutableArray.CreateBuilder<string>();
            arm.Add($"{prefix}_0 = {index};");
            if (references[index] is { } caseReference)
            {
                var payload = LowerFlat(
                    document,
                    caseReference,
                    CasePayload(type, kind, value, index, variantNames),
                    $"{prefix}_c{index}",
                    exportBoundary,
                    sent);
                declarations.AddRange(payload.Declarations);
                arm.AddRange(payload.Setup);
                var caseKinds = _flattener.Flatten(cases[index].Type!);
                arm.AddRange(payload.Values.Select((slotValue, slot) =>
                    $"{prefix}_{slot + 1} = {_slotCoercions.Format(new WitFlatSlotCoercionRequest(slotValue, caseKinds[slot], joined[slot + 1]))};"));
                cleanup.AddRange(payload.Cleanup);
            }
            arms.Add(arm.ToImmutable());
        }
        var setup = ImmutableArray.CreateBuilder<string>();
        if (type.Kind is CanonicalAbiTypeKind.Option or CanonicalAbiTypeKind.Result)
        {
            setup.Add(type.Kind == CanonicalAbiTypeKind.Option ? $"if (!{value}.HasValue)" : $"if ({value}.IsOk)");
            setup.Add("{");
            setup.AddRange(arms[0].Select(Indented));
            setup.Add("}");
            setup.Add("else");
            setup.Add("{");
            setup.AddRange(arms[1].Select(Indented));
            setup.Add("}");
        }
        else
        {
            var names = variantNames
                ?? throw new InvalidOperationException("Variant member names were not resolved.");

            var typeName = _syntax.Format(
                new WitBindingSyntaxRequest.TypeName(document, reference));

            setup.Add($"switch ({value}.{names.TagProperty})");
            setup.Add("{");

            for (var index = 0; index < cases.Length; index++)
            {
                setup.Add($"    case {typeName}Tag.{names.CaseTags[index]}:");
                setup.AddRange(arms[index].Select(line => "        " + line));
                setup.Add("        break;");
            }

            setup.Add("    default: throw new ArgumentException();");
            setup.Add("}");
        }
        return new(declarations.ToImmutable(), setup.ToImmutable(),
            [.. joined.Select((_, index) => $"{prefix}_{index}")], cleanup.ToImmutable());
    }

    private static string CasePayload(
        CanonicalAbiType type,
        JsonProperty kind,
        string value,
        int index,
        WitVariantMemberNames? variantNames) => type.Kind switch
        {
            CanonicalAbiTypeKind.Option => $"{value}.Value",
            CanonicalAbiTypeKind.Result => index == 0 ? $"{value}.Ok" : $"{value}.Error",
            _ => $"{value}.{variantNames!.PayloadProperties[index]}",
        };

    private static string Indented(string line) => "    " + line;

    private static ImmutableArray<string> LowerFlagsFlat(int count, string value)
    {
        if (count <= 32)
        {
            return [$"unchecked((int){value})"];
        }
        if (count <= 64)
        {
            return [$"unchecked((int)(uint)(ulong){value})", $"unchecked((int)((ulong){value} >> 32))"];
        }
        return [.. Enumerable.Range(0, (count + 31) / 32).Select(index => $"unchecked((int){value}.GetWord({index}))")];
    }

    private static FlatLowering Concatenate(IReadOnlyList<FlatLowering> parts) => new(
        [.. parts.SelectMany(part => part.Declarations)],
        [.. parts.SelectMany(part => part.Setup)],
        [.. parts.SelectMany(part => part.Values)],
        [.. parts.SelectMany(part => part.Cleanup)]);

    // A record's field types or a tuple's element types, in order.
    private static WitTypeReference[] AggregateFields(WitDocument document, WitTypeReference reference)
    {
        var kind = document.Types[((WitTypeReference.Defined)reference).Id].Kind.EnumerateObject().Single();
        return kind.Name == "record"
            ? [.. kind.Value.GetProperty("fields").EnumerateArray().Select(field => Reference(field.GetProperty("type")))]
            : [.. kind.Value.GetProperty("types").EnumerateArray().Select(Reference)];
    }

    private string LiftFromMemory(
        WitDocument document,
        WitTypeReference reference,
        string address,
        bool exportResource = false)
    {
        if (reference is WitTypeReference.Primitive primitive)
        {
            return LiftPrimitiveFromMemory(primitive.Name, address, "0");
        }
        var type = _types.Resolve(document, reference);
        var defined = (WitTypeReference.Defined)reference;
        if (type.Kind is CanonicalAbiTypeKind.Stream or CanonicalAbiTypeKind.Future)
        {
            return $"__WitIntrinsics.{IntrinsicsClass(type.Kind, defined.Id)}.Lift(CanonicalAbi.ReadInt32({address}, 0))";
        }
        if (type.Kind is CanonicalAbiTypeKind.OwnedResource or
            CanonicalAbiTypeKind.BorrowedResource)
        {
            var handle = $"unchecked((uint)CanonicalAbi.ReadInt32({address}, 0))";
            // An indirect resource is only a parameter on an exported
            // function; resource results have one flat slot and cannot be
            // indirect.
            return $"{_syntax.Format(new WitBindingSyntaxRequest.TypeName(document, reference))}.LiftExport({handle}, {(type.Kind == CanonicalAbiTypeKind.OwnedResource ? "true" : "false")})";
        }
        if (type.Kind == CanonicalAbiTypeKind.List)
        {
            return $"__CanonicalMarshalling.LiftType{defined.Id}(CanonicalAbi.ReadAddress({address}, 0), CanonicalAbi.ReadAddress({address}, (nuint)UIntPtr.Size), {(exportResource ? "true" : "false")})";
        }
        return $"__CanonicalMarshalling.LiftType{defined.Id}({address}, {(exportResource ? "true" : "false")})";
    }

    private void WriteParameterBlock(
        CodeWriter writer,
        WitDocument document,
        WitFunction witFunction,
        CanonicalAbiFunction function,
        IReadOnlyList<ParameterLowering> lowerings,
        string address)
    {
        var record = ParameterRecord(function);
        var layout32 = _layouts.Plan(record, WasmTarget.Wasm32);
        var layout64 = _layouts.Plan(record, WasmTarget.Wasm64);
        for (var index = 0; index < function.Parameters.Length; index++)
        {
            var offset = Width(
                layout32.Fields[index].Offset,
                layout64.Fields[index].Offset);
            foreach (var statement in WriteFlat(
                         document,
                         witFunction.Parameters[index].Type,
                         address,
                         offset,
                         lowerings[index].FlatExpressions))
            {
                writer.Line(statement);
            }
        }
    }

    private ImmutableArray<string> ReadFlat(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset)
    {
        var type = _types.Resolve(document, reference);
        var readers = new Dictionary<CanonicalAbiTypeKind, Func<ImmutableArray<string>>>
        {
            [CanonicalAbiTypeKind.Bool] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.S8] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.U8] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.S16] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.U16] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.S32] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.U32] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.Character] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.Enum] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.OwnedResource] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.BorrowedResource] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.Stream] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.Future] = () => [ReadI32(document, reference, address, offset)],
            [CanonicalAbiTypeKind.S64] = () => [$"CanonicalAbi.ReadInt64({address}, {offset})"],
            [CanonicalAbiTypeKind.U64] = () => [$"CanonicalAbi.ReadInt64({address}, {offset})"],
            [CanonicalAbiTypeKind.F32] = () => [$"CanonicalAbi.ReadSingle({address}, {offset})"],
            [CanonicalAbiTypeKind.F64] = () => [$"CanonicalAbi.ReadDouble({address}, {offset})"],
            [CanonicalAbiTypeKind.Text] = () =>
                [$"CanonicalAbi.ReadAddress({address}, {offset})",
                    $"CanonicalAbi.ReadAddress({address}, {Add(offset, "(nuint)UIntPtr.Size")})"],
            [CanonicalAbiTypeKind.List] = () =>
                [$"CanonicalAbi.ReadAddress({address}, {offset})",
                    $"CanonicalAbi.ReadAddress({address}, {Add(offset, "(nuint)UIntPtr.Size")})"],
            [CanonicalAbiTypeKind.Alias] = () =>
                ReadFlat(document, AliasReference(document, reference), address, offset),
            [CanonicalAbiTypeKind.Record] = () =>
                ReadAggregate(document, reference, address, offset),
            [CanonicalAbiTypeKind.Tuple] = () =>
                ReadAggregate(document, reference, address, offset),
            [CanonicalAbiTypeKind.Flags] = () => ReadFlags(type, address, offset),
            [CanonicalAbiTypeKind.Option] = () =>
                ReadVariant(document, reference, address, offset),
            [CanonicalAbiTypeKind.Result] = () =>
                ReadVariant(document, reference, address, offset),
            [CanonicalAbiTypeKind.Variant] = () =>
                ReadVariant(document, reference, address, offset),
        };
        return readers[type.Kind]();
    }

    private ImmutableArray<string> WriteFlat(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset,
        IReadOnlyList<string> values)
    {
        var type = _types.Resolve(document, reference);
        if (type.Kind == CanonicalAbiTypeKind.Alias)
        {
            return WriteFlat(
                document,
                AliasReference(document, reference),
                address,
                offset,
                values);
        }
        if (type.Kind is CanonicalAbiTypeKind.Option or
            CanonicalAbiTypeKind.Result or CanonicalAbiTypeKind.Variant)
        {
            return WriteVariantFlat(document, reference, address, offset, values);
        }
        if (type.Kind is CanonicalAbiTypeKind.Record or CanonicalAbiTypeKind.Tuple)
        {
            return WriteAggregateFlat(document, reference, address, offset, values);
        }
        var slots = ReadFlat(document, reference, address, offset);
        var statements = ImmutableArray.CreateBuilder<string>();
        for (var index = 0; index < slots.Length; index++)
        {
            statements.Add(WriteSlot(slots[index], values[index]));
        }
        return statements.ToImmutable();
    }

    private ImmutableArray<string> WriteAggregateFlat(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset,
        IReadOnlyList<string> values)
    {
        var type = _types.Resolve(document, reference);
        var layout32 = _layouts.Plan(type, WasmTarget.Wasm32);
        var layout64 = _layouts.Plan(type, WasmTarget.Wasm64);
        var definition = document.Types[((WitTypeReference.Defined)reference).Id];
        var kind = definition.Kind.EnumerateObject().Single();
        var references = kind.Name == "record"
            ? kind.Value.GetProperty("fields").EnumerateArray()
                .Select(field => Reference(field.GetProperty("type"))).ToArray()
            : kind.Value.GetProperty("types").EnumerateArray()
                .Select(Reference).ToArray();
        var statements = ImmutableArray.CreateBuilder<string>();
        var flatIndex = 0;
        for (var index = 0; index < references.Length; index++)
        {
            var field = references[index];
            var fieldWidth = _flattener.Flatten(_types.Resolve(document, field)).Length;
            statements.AddRange(WriteFlat(
                document,
                field,
                address,
                Add(offset, Width(
                    layout32.Fields[index].Offset,
                    layout64.Fields[index].Offset)),
                values.Skip(flatIndex).Take(fieldWidth).ToArray()));
            flatIndex += fieldWidth;
        }
        return statements.ToImmutable();
    }

    private ImmutableArray<string> ReadAggregate(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset)
    {
        var type = _types.Resolve(document, reference);
        var layout32 = _layouts.Plan(type, WasmTarget.Wasm32);
        var layout64 = _layouts.Plan(type, WasmTarget.Wasm64);
        var definition = document.Types[((WitTypeReference.Defined)reference).Id];
        var kind = definition.Kind.EnumerateObject().Single();
        var references = kind.Name == "record"
            ? kind.Value.GetProperty("fields").EnumerateArray()
                .Select(field => Reference(field.GetProperty("type"))).ToArray()
            : kind.Value.GetProperty("types").EnumerateArray()
                .Select(Reference).ToArray();
        return [.. references.SelectMany((field, index) => ReadFlat(
            document,
            field,
            address,
            Add(offset, Width(layout32.Fields[index].Offset,
                layout64.Fields[index].Offset))))];
    }

    private ImmutableArray<string> ReadVariant(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset)
    {
        var type = _types.Resolve(document, reference);
        var cases = VariantCases(type);
        var joined = _flattener.Flatten(type);
        var tag = ReadDiscriminant(type, address, offset);
        var result = ImmutableArray.CreateBuilder<string>();
        result.Add(tag);
        var payloadOffset = Add(offset, PayloadOffset(type));
        var references = VariantCaseReferences(document, reference);
        var caseValues = references.Select(caseReference => caseReference is null
                ? ImmutableArray<string>.Empty
                : ReadFlat(document, caseReference,
                    address, payloadOffset))
            .ToArray();
        var caseKinds = cases.Select(@case => @case.Type is null
                ? ImmutableArray<CliValueKind>.Empty
                : _flattener.Flatten(@case.Type))
            .ToArray();
        for (var slot = 1; slot < joined.Length; slot++)
        {
            var arms = Enumerable.Range(0, cases.Length).Select(index =>
            {
                var value = slot - 1 < caseValues[index].Length
                    ? _slotCoercions.Format(new WitFlatSlotCoercionRequest(
                        caseValues[index][slot - 1],
                        caseKinds[index][slot - 1],
                        joined[slot]))
                    : _slotCoercions.Format(new WitFlatSlotCoercionRequest(
                        Zero(joined[slot]),
                        joined[slot],
                        joined[slot]));
                return $"{index} => {value}";
            });
            result.Add($"{tag} switch {{ {string.Join(", ", arms)}, _ => throw new ArgumentException() }}");
        }
        return result.ToImmutable();
    }

    private ImmutableArray<string> WriteVariantFlat(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset,
        IReadOnlyList<string> values)
    {
        var type = _types.Resolve(document, reference);
        var cases = VariantCases(type);
        var joined = _flattener.Flatten(type);
        var statements = ImmutableArray.CreateBuilder<string>();
        statements.Add(WriteDiscriminant(type, address, offset, values[0]));
        statements.Add($"switch (CanonicalAbi.LiftDiscriminant({values[0]}, {cases.Length})) {{");
        var payloadOffset = Add(offset, PayloadOffset(type));
        var references = VariantCaseReferences(document, reference);
        for (var index = 0; index < cases.Length; index++)
        {
            statements.Add($"case {index}:");
            if (references[index] is not null)
            {
                var referenceForCase = references[index]!;
                var kinds = _flattener.Flatten(cases[index].Type!);
                var converted = kinds.Select((kind, slot) =>
                    _slotCoercions.Format(new WitFlatSlotCoercionRequest(
                        values[slot + 1],
                        joined[slot + 1],
                        kind))).ToArray();
                statements.AddRange(WriteFlat(document, referenceForCase,
                    address, payloadOffset, converted));
            }
            statements.Add("break;");
        }
        statements.Add("}");
        return statements.ToImmutable();
    }

#pragma warning disable CS8509 // reader expressions originate from ReadFlat's closed set
    private static readonly Dictionary<
        string,
        Func<string, (string Method, string Converted)>> WritableReaders =
        new Dictionary<string, Func<string, (string Method, string Converted)>>(StringComparer.Ordinal)
        {
            ["ReadByte"] = value => ("WriteByte", $"checked((byte)({value}))"),
            ["ReadUInt16"] = value => ("WriteUInt16", $"checked((ushort)({value}))"),
            ["ReadInt32"] = value => ("WriteInt32", value),
            ["ReadInt64"] = value => ("WriteInt64", value),
            ["ReadSingle"] = value => ("WriteSingle", value),
            ["ReadDouble"] = value => ("WriteDouble", value),
            ["ReadAddress"] = value => ("WriteAddress", value),
        };

    private static string WriteSlot(
        string readExpression,
        string value)
    {
        const string prefix = "CanonicalAbi.Read";
        var methodStart = readExpression.IndexOf(prefix, StringComparison.Ordinal);
        var argumentsStart = readExpression.IndexOf('(', methodStart);
        var readMethod = readExpression[(methodStart + "CanonicalAbi.".Length)..argumentsStart];
        var (method, converted) = WritableReaders[readMethod](value);
        var arguments = readExpression[(argumentsStart + 1)..^1];
        return $"CanonicalAbi.{method}({arguments}, {converted});";
    }

#pragma warning restore CS8509

#pragma warning disable CS8509 // primitive names are validated by WitCanonicalTypeResolver
    private static readonly Dictionary<string, Func<string, string>> LowerPrimitiveOperations =
        new Dictionary<string, Func<string, string>>(StringComparer.Ordinal)
        {
            ["bool"] = value => $"{value} ? 1 : 0",
            ["s8"] = value => $"(int)({value})",
            ["s16"] = value => $"(int)({value})",
            ["s32"] = value => $"(int)({value})",
            ["u8"] = value => $"unchecked((int)({value}))",
            ["u16"] = value => $"unchecked((int)({value}))",
            ["u32"] = value => $"unchecked((int)({value}))",
            ["s64"] = value => value,
            ["u64"] = value => $"unchecked((long)({value}))",
            ["f32"] = value => value,
            ["f64"] = value => value,
            ["char"] = value => $"unchecked((int)CanonicalAbi.LiftCharacter(unchecked((int)({value}))))",
        };

    private static string LowerPrimitive(string name, string value) =>
        LowerPrimitiveOperations[name](value);

    private static readonly Dictionary<string, Func<string, string>> LiftPrimitiveOperations =
        new Dictionary<string, Func<string, string>>(StringComparer.Ordinal)
        {
            ["bool"] = value => $"CanonicalAbi.LiftBoolean({value})",
            ["s8"] = value => $"unchecked((sbyte)({value}))",
            ["u8"] = value => $"unchecked((byte)({value}))",
            ["s16"] = value => $"unchecked((short)({value}))",
            ["u16"] = value => $"unchecked((ushort)({value}))",
            ["s32"] = value => value,
            ["u32"] = value => $"unchecked((uint)({value}))",
            ["s64"] = value => value,
            ["u64"] = value => $"unchecked((ulong)({value}))",
            ["f32"] = value => value,
            ["f64"] = value => value,
            ["char"] = value => $"CanonicalAbi.LiftCharacter({value})",
        };

    private static string LiftPrimitive(string name, string value) =>
        LiftPrimitiveOperations[name](value);

    private static readonly Dictionary<string, Func<string, string, string>> LiftPrimitiveFromMemoryOperations =
        new Dictionary<string, Func<string, string, string>>(StringComparer.Ordinal)
        {
            ["bool"] = (address, offset) => $"CanonicalAbi.LiftBoolean(CanonicalAbi.ReadByte({address}, {offset}))",
            ["s8"] = (address, offset) => $"unchecked((sbyte)CanonicalAbi.ReadByte({address}, {offset}))",
            ["u8"] = (address, offset) => $"CanonicalAbi.ReadByte({address}, {offset})",
            ["s16"] = (address, offset) => $"unchecked((short)CanonicalAbi.ReadUInt16({address}, {offset}))",
            ["u16"] = (address, offset) => $"CanonicalAbi.ReadUInt16({address}, {offset})",
            ["s32"] = (address, offset) => $"CanonicalAbi.ReadInt32({address}, {offset})",
            ["u32"] = (address, offset) => $"unchecked((uint)CanonicalAbi.ReadInt32({address}, {offset}))",
            ["s64"] = (address, offset) => $"CanonicalAbi.ReadInt64({address}, {offset})",
            ["u64"] = (address, offset) => $"unchecked((ulong)CanonicalAbi.ReadInt64({address}, {offset}))",
            ["f32"] = (address, offset) => $"CanonicalAbi.ReadSingle({address}, {offset})",
            ["f64"] = (address, offset) => $"CanonicalAbi.ReadDouble({address}, {offset})",
            ["char"] = (address, offset) => $"CanonicalAbi.LiftCharacter(CanonicalAbi.ReadInt32({address}, {offset}))",
            ["string"] = (address, offset) => $"CanonicalAbi.LiftString(CanonicalAbi.ReadAddress({address}, {offset}), CanonicalAbi.ReadAddress({address}, {Add(offset, "(nuint)UIntPtr.Size")}))",
        };

    private static string LiftPrimitiveFromMemory(
        string name,
        string address,
        string offset) => LiftPrimitiveFromMemoryOperations[name](address, offset);

    private string ReadI32(
        WitDocument document,
        WitTypeReference reference,
        string address,
        string offset)
    {
        var type = _types.Resolve(document, reference);
        if (type.Kind == CanonicalAbiTypeKind.Enum)
        {
            return ReadDiscriminant(type, address, offset);
        }
        return $"CanonicalAbi.ReadInt32({address}, {offset})";
    }
#pragma warning restore CS8509

    private static readonly Dictionary<int, Func<string, string, int, string>> FlagReaders =
        new Dictionary<int, Func<string, string, int, string>>
        {
            [1] = (address, offset, _) =>
                $"CanonicalAbi.ReadByte({address}, {offset})",
            [2] = (address, offset, _) =>
                $"CanonicalAbi.ReadUInt16({address}, {offset})",
            [3] = (address, offset, index) =>
                $"CanonicalAbi.ReadInt32({address}, {Add(offset, $"(nuint){index * 4}")})",
        };

    private static ImmutableArray<string> ReadFlags(
        CanonicalAbiType type,
        string address,
        string offset)
    {
        var width = Math.Clamp((type.FlagsCount + 7) / 8, 1, 3);
        var reader = FlagReaders[width];
        return [.. Enumerable.Range(
            0,
            Math.Max(1, (type.FlagsCount + 31) / 32))
            .Select(index => reader(address, offset, index))];
    }

    private static ImmutableArray<CanonicalAbiCase> VariantCases(
        CanonicalAbiType type)
    {
        if (type.Kind == CanonicalAbiTypeKind.Option)
        {
            return [new("none", null), new("some", type.ElementType)];
        }
        if (type.Kind == CanonicalAbiTypeKind.Result)
        {
            return [new("ok", type.SuccessType), new("error", type.ErrorType)];
        }
        return type.Cases;
    }

    private static ImmutableArray<WitTypeReference?> VariantCaseReferences(
        WitDocument document,
        WitTypeReference reference)
    {
        var definition = document.Types[((WitTypeReference.Defined)reference).Id];
        var kind = definition.Kind.EnumerateObject().Single();
        if (kind.Name == "option")
        {
            return [null, Reference(kind.Value)];
        }
        if (kind.Name == "result")
        {
            return
            [
                NullableReference(kind.Value.GetProperty("ok")),
                NullableReference(kind.Value.GetProperty("err")),
            ];
        }
        return [.. kind.Value.GetProperty("cases").EnumerateArray()
            .Select(item => NullableReference(item.GetProperty("type")))];
    }

    private static WitTypeReference? NullableReference(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : Reference(value);

    private string ReadDiscriminant(
        CanonicalAbiType type,
        string address,
        string offset)
    {
        var size = _layouts.Plan(type, WasmTarget.Wasm32).DiscriminantSize;
        if (size == 0)
        {
            size = _layouts.Plan(type, WasmTarget.Wasm32).Size;
        }
        return size switch
        {
            1 => $"CanonicalAbi.ReadByte({address}, {offset})",
            2 => $"CanonicalAbi.ReadUInt16({address}, {offset})",
            _ => $"CanonicalAbi.ReadInt32({address}, {offset})",
        };
    }

    private string WriteDiscriminant(
        CanonicalAbiType type,
        string address,
        string offset,
        string value)
    {
        var size = _layouts.Plan(type, WasmTarget.Wasm32).DiscriminantSize;
        return size switch
        {
            1 => $"CanonicalAbi.WriteByte({address}, {offset}, checked((byte)({value})));",
            2 => $"CanonicalAbi.WriteUInt16({address}, {offset}, checked((ushort)({value})));",
            _ => $"CanonicalAbi.WriteInt32({address}, {offset}, ({value}));",
        };
    }

    private string PayloadOffset(CanonicalAbiType type) => Width(
        _layouts.Plan(type, WasmTarget.Wasm32).PayloadOffset,
        _layouts.Plan(type, WasmTarget.Wasm64).PayloadOffset);

    private string Size(CanonicalAbiType type) => Width(
        _layouts.Plan(type, WasmTarget.Wasm32).Size,
        _layouts.Plan(type, WasmTarget.Wasm64).Size);

    private string Alignment(CanonicalAbiType type) => Width(
        _layouts.Plan(type, WasmTarget.Wasm32).Alignment,
        _layouts.Plan(type, WasmTarget.Wasm64).Alignment);

    private static string Width(int wasm32, int wasm64) => wasm32 == wasm64
        ? $"(nuint){wasm32}"
        : $"(nuint)(UIntPtr.Size == 8 ? {wasm64} : {wasm32})";

    private static string Add(string left, string right) =>
        right is "0" or "(nuint)0" ? left : left is "0" or "(nuint)0" ? right : $"{left} + {right}";

    private static string Zero(CliValueKind kind) => kind switch
    {
        CliValueKind.F4 => "0f",
        CliValueKind.F8 => "0d",
        CliValueKind.I8 => "0L",
        _ => "0",
    };

    private static readonly Dictionary<CliValueKind, string> RawTypes =
        new Dictionary<CliValueKind, string>
        {
            [CliValueKind.Void] = "void",
            [CliValueKind.I4] = "int",
            [CliValueKind.I8] = "long",
            [CliValueKind.F4] = "float",
            [CliValueKind.F8] = "double",
            [CliValueKind.ManagedAddress] = "nuint",
        };

    private static string RawType(CliValueKind kind) => RawTypes[kind];

    private static string RawParameters(CanonicalAbiCoreSignature signature) =>
        string.Join(", ", signature.Parameters.Select((kind, index) =>
            $"{RawType(kind)} {RawParameterName(signature, index)}"));

    private static string RawParameterName(
        CanonicalAbiCoreSignature signature,
        int index)
    {
        // A lowered import's result pointer follows its parameters, whether the core function
        // returns nothing or, lowered with `async`, a subtask status.
        var parameterCount = signature.IndirectParameters ? 1 : signature.FlatParameters.Length;
        if (signature.IndirectResult &&
            signature.Parameters.Length == parameterCount + 1 &&
            index == signature.Parameters.Length - 1)
        {
            return "__result";
        }
        return signature.IndirectParameters ? "__parameters" : $"__f{index}";
    }

    private static string PostReturnParameter(
        CanonicalAbiCoreSignature signature) => signature.IndirectResult
            ? "nuint __result"
            : signature.Result == CliValueKind.Void
                ? string.Empty
                : $"{RawType(signature.Result)} __result";

    private static string IntrinsicsClass(CanonicalAbiTypeKind kind, int id) =>
        (kind == CanonicalAbiTypeKind.Stream ? "Stream" : "Future") + id;

    private WitBindingFunctionModel Model(
        WitDocument document,
        string interfaceName,
        WitFunction function,
        CanonicalAbiDirection direction)
        => _models.Build(document, interfaceName, function, direction);

    private static CanonicalAbiType ParameterRecord(CanonicalAbiFunction function) =>
        new(CanonicalAbiTypeKind.Record,
            CliTypeIdentity.FromStackKind(CliValueKind.Unknown))
        {
            Fields = [.. function.Parameters.Select(parameter =>
                new CanonicalAbiField(parameter.Name, parameter.Type))],
        };

    private static WitTypeReference AliasReference(
        WitDocument document,
        WitTypeReference reference)
    {
        var definition = document.Types[((WitTypeReference.Defined)reference).Id];
        return Reference(definition.Kind.EnumerateObject().Single().Value);
    }

    private static WitTypeReference Reference(JsonElement value) =>
        value.ValueKind == JsonValueKind.String
            ? new WitTypeReference.Primitive(value.GetString()!)
            : new WitTypeReference.Defined(value.GetInt32());

    private sealed record ParameterLowering(
        ImmutableArray<string> Declarations,
        ImmutableArray<string> Setup,
        ImmutableArray<string> FlatExpressions,
        ImmutableArray<string> Cleanup,
        // What gives up a resource the callee takes, once every argument is lowered.
        ImmutableArray<string> Transfer);

    private sealed record LiftedParameters(
        ImmutableArray<string> Arguments,
        ImmutableArray<string> Cleanup);

    private sealed record FlatLowering(
        ImmutableArray<string> Declarations,
        ImmutableArray<string> Setup,
        ImmutableArray<string> Values,
        ImmutableArray<string> Cleanup);
}
