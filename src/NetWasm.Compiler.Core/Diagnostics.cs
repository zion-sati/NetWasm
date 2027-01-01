// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Core;

public enum DiagnosticCode
{
    InvalidCommandLine = 1000,
    UnsupportedCil = 1001,
    InvalidCil = 1002,
    UnsupportedMetadata = 1003,
    AssemblyResolution = 1004,
    DuplicateAssembly = 1005,
    InvalidEntryPoint = 1006,
    IrreducibleControlFlow = 1007,
    RuntimeContract = 1008,
    ComponentContract = 1009,
    ComponentToolchain = 1010,
    CompilerInvariant = 1011,
    NativeInterop = 1012,
    // A function past a limit engines put on one function: body size, locals or parameters.
    FunctionLimit = 1013,
    // A host could not read or write a file, or failed unexpectedly.
    HostFailure = 1014,
    // A program's NetWasmPlatformAttribute declaration is invalid.
    PlatformService = 1015,
    // A resolved type has no member matching a reference's name, signature or shape. A warning where the method
    // naming it compiles to a body that throws MissingMethodException or MissingFieldException instead, unless the
    // project makes it an error.
    MissingApi = 1016,
    // A warning: a reached P/Invoke names a native library the application does not link, so it throws
    // DllNotFoundException when called.
    UnlinkedNativeLibrary = 1017,
    // A warning: a library's JavaScript binding that .NET's browser binding generator wrote has a shape NetWasm's
    // JavaScript interop does not take, so the method stays ordinary code: JavaScript cannot call the export, and
    // calling the import throws PlatformNotSupportedException.
    DeclinedJavaScriptBinding = 1018,
    // A warning: a reached attribute query the compiler cannot answer keeps its run-time path, which throws
    // PlatformNotSupportedException when reached: an attribute it selects cannot be built, its target or filter is known
    // only at run time, its target is a member other than a type, or a delegate, a function pointer or a method handle
    // hides its arguments.
    UnplannedAttributeQuery = 1019,
    // An attribute the program depends on can be read only through member reflection, which NetWasm does not have: a
    // [JsonStringEnumMemberName] on an enum the program serializes would be ignored, so the build fails, naming the
    // enum and the field.
    UnreadableMemberAttribute = 1020,
    // A warning: a method instance's generic instantiation grows through its own code past the generic cycle cutoff, so
    // it is not compiled and calling it throws TypeLoadException, as Native AOT's IL3054.
    GenericRecursion = 1021,
    // A warning: with code splitting (NetWasmCodeSplitting) on, a LazyModule.LoadAsync call the build cannot cut into a
    // piece; its code stays in the main module.
    CodeSplitting = 1022,
    // A warning: a program no JavaScript host runs reaches JavaScript interop, which throws PlatformNotSupportedException
    // there: a core library member that needs a JavaScript host, a library's generated JavaScript import or NetWasm's
    // own. NetWasmJavaScriptInteropAsError makes it an error that names every one.
    JavaScriptInteropWithoutHost = 1023,
    // An error: code splitting for a build no JavaScript host runs (a plain core module, or a WIT world without the
    // JavaScript export boundary), which has no host to load the pieces.
    CodeSplittingWithoutJavaScriptHost = 1024,
    // A warning: a reached UnsafeAccessor declares a shape whose result .NET leaves undefined (an
    // UnsafeAccessorTypeAttribute byref receiver of a class, or an in receiver of a value type for a field), where
    // desktop reads or writes the wrong memory or crashes, so it compiles to a body that throws
    // PlatformNotSupportedException when called.
    UndefinedUnsafeAccessor = 1025,
    // An error: a hot-reload build asked for at a level other than O0, or naming an assembly the program does not have.
    HotReload = 1026,
    // A call replacement list (nwc's -callreplacements) is malformed, was made for another build of an assembly, or
    // names a call or a method that does not fit.
    InvalidCallReplacement = 1027,
    // An error: a barebones program reaches code that needs what it does not have: exceptions. The message names every
    // site.
    BarebonesConstruct = 1028,
    // A warning: a reached Marshal.GetFunctionPointerForDelegate(Delegate) or GetDelegateForFunctionPointer(IntPtr, Type),
    // which names no delegate type to compile the conversion for, so it throws PlatformNotSupportedException.
    UntypedDelegateMarshalling = 1029,
    // A warning: the compile is done but could not be kept for the next one, which compiles the whole program again.
    CompileNotKept = 1030,
    // A warning: a class of a barebones program declares a Delete() of its own, which C# calls in place of the extension
    // method that frees an object's memory.
    HidingDelete = 1033,
    GenericExpansion = 2001,
}

/// <summary>The metadata source requiring an operation, with its closed identity when known.</summary>
public sealed record CompilerDiagnosticContext(EntityKey Source, string? InstanceIdentity = null)
{
    public CliTypeIdentity? DeclaringType { get; init; }
}

public enum CompilerDependencyKind { TypeStructure, BaseType, Interface, TypeArgument, MethodDependency, FieldStorage }

/// <summary>A requiring source and the dependency it introduced.</summary>
public sealed record CompilerDependencyStep(CompilerDiagnosticContext Source, CompilerDependencyKind Kind);

public sealed record CompilerDiagnostic(
    DiagnosticCode Code,
    string Message,
    string? Method = null,
    int? IlOffset = null)
{
    public CompilerDiagnosticContext? Context { get; init; }
    public CompilationReferenceOrigin? Origin { get; init; }
    public ImmutableArray<CompilerDependencyStep> DependencyChain { get; init; } = [];

    // For a function over an engine limit (FunctionLimit), the methods whose functions are over it and could
    // compile smaller with less inlining into them; empty when no recompile can help.
    public ImmutableArray<EntityKey> LimitExceedingMethods { get; init; } = [];

    // For a member a method's IL names that its declaring type lacks (MissingApi), that member.
    public MissingMemberReference? MissingMember { get; init; }

    public string Id => Code == DiagnosticCode.GenericExpansion
        ? "NWA2001"
        : $"NW{(int)Code:0000}";

    public override string ToString()
    {
        var location = Method is null
            ? string.Empty
            : IlOffset is null
                ? $"{Method}: "
                : $"{Method} IL_{IlOffset.Value:x4}: ";
        var origin = Origin is { PackageId: { Length: > 0 } packageId } input
            ? $" [package {packageId}" +
                (string.IsNullOrEmpty(input.PackageVersion) ? "" : $" {input.PackageVersion}") +
                (string.IsNullOrEmpty(input.AssetPath) ? "" : $"; {input.AssetPath}") + "]"
            : string.Empty;
        var chain = DependencyChain.IsDefaultOrEmpty
            ? string.Empty
            : " [required through " + string.Join(" -> ", DependencyChain.Select(step =>
                (step.Source.InstanceIdentity ?? step.Source.Source.ToString()) + " (" + step.Kind + ")")) + "]";
        return $"{Id}: {location}{Message}{origin}{chain}";
    }
}

public sealed class CompilerException : Exception
{
    public CompilerException(CompilerDiagnostic diagnostic) : this(diagnostic, null)
    {
    }

    public CompilerException(CompilerDiagnostic diagnostic, Exception? innerException)
        : base(diagnostic.ToString(), innerException)
    {
        Diagnostic = diagnostic;
    }

    public CompilerDiagnostic Diagnostic { get; }
}
