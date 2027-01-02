// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.SwitchDecidedBodies;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// The members of .NET's generated SR class as its libraries are compiled: offsets are indices.
internal static class LookupBodies
{
    internal static readonly AssemblyIdentity Library = new("Library");
    internal static readonly CliTypeIdentity StringType = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    internal static readonly CliTypeIdentity Table = CliTypeIdentity.Named(Library, "FxResources.Library", "SR", false);
    private static readonly CliTypeIdentity SystemType = CliTypeIdentity.Named(Library, "System", "Type", false);
    private static readonly CliTypeIdentity Manager = CliTypeIdentity.Named(Library, "System.Resources", "ResourceManager", false);

    internal static CilInstruction Argument(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    internal static CilInstruction Local(CilOperation operation, int index = 0) => new(0, 1, operation, new CilOperand.Index(index));

    internal static CilInstruction Field(CilOperation operation, int field = 1) =>
        new(0, 1, operation, new CilOperand.Entity(new EntityKey(Library, 0x04000000 + field)));

    internal static CilInstruction Token(CliTypeIdentity type) => new(0, 1, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type));

    internal static CilInstruction Calling(CilOperation operation, string name, CliTypeIdentity type, params ImmutableArray<CliTypeIdentity> parameters) =>
        Call(Method(name, parameters: parameters, result: StringType) with { DeclaringType = type }) with { Operation = operation };

    // string GetResourceString(string resourceKey)
    internal static MethodInstanceModel Lookup() => Method("GetResourceString", parameters: [StringType], result: StringType);

    // if (Switch()) return key; string? text = null; try { text = ResourceManager.GetString(key); } catch { } return text;
    internal static CilMethodBody LookupBody(Action<CilInstruction[]>? change = null)
    {
        CilInstruction[] instructions =
        [
            Call(), Branch(CilOperation.BranchIfFalse, 4), Argument(0), Return(),
            Instruction(CilOperation.LoadNull), Local(CilOperation.StoreLocal), Call(Method("get_ResourceManager")), Argument(0),
            Calling(CilOperation.CallVirtual, "GetString", Manager, StringType), Local(CilOperation.StoreLocal), Branch(CilOperation.Leave, 13),
            Instruction(CilOperation.Pop), Branch(CilOperation.Leave, 13),
            Local(CilOperation.LoadLocal), Return(),
        ];
        change?.Invoke(instructions);
        return Body(instructions) with { ExceptionRegions = [new(CilExceptionRegionKind.Catch, 6, 5, 11, 2, null, null)] };
    }

    // s_resourceManager ?? (s_resourceManager = new ResourceManager(typeof(FxResources.Library.SR)))
    internal static CilMethodBody AccessorBody(Action<CilInstruction[]>? change = null)
    {
        CilInstruction[] instructions =
        [
            Field(CilOperation.LoadStaticField), Instruction(CilOperation.Duplicate), Branch(CilOperation.BranchIfTrue, 9), Instruction(CilOperation.Pop),
            Token(Table), Calling(CilOperation.Call, "GetTypeFromHandle", SystemType, StringType), Calling(CilOperation.NewObject, ".ctor", Manager, SystemType),
            Instruction(CilOperation.Duplicate), Field(CilOperation.StoreStaticField), Return(),
        ];
        change?.Invoke(instructions);
        return Body(instructions);
    }

    internal static CilInstruction ManagerCall(CilOperation operation, string name, int parameters) =>
        Calling(operation, name, Manager, [.. Enumerable.Repeat(StringType, parameters)]);

    // The callee's body, or none that can be read.
    internal sealed class Bodies(CilMethodBody? callee) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = callee;
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);
    }
}
