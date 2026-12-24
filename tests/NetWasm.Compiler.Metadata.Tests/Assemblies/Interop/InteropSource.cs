// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Interop;

// The interop attributes a source uses, declared in it.
internal static class InteropSource
{
    internal const string Attributes = """
        #nullable enable
        namespace System.Runtime.InteropServices.JavaScript
        {
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class JSImportAttribute : Attribute { public JSImportAttribute(string name) { } public JSImportAttribute(string name, string module) { } }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class JSImportPromiseAttribute(string name) : Attribute { }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
            public sealed class JSExportAttribute : Attribute { public JSExportAttribute() { } public JSExportAttribute(string name) { } }
            public abstract class JSType { public sealed class Number : JSType { } public sealed class BigInt : JSType { } }
            public sealed class JSMarshalAsAttribute<T> : Attribute where T : JSType { }
        }
        namespace System.Runtime.InteropServices.WebAssembly
        {
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class WitImportAttribute(string scope, string name) : Attribute { }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class ComponentBuiltInAttribute(string scope, string name) : Attribute { }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class WitExportAttribute(string scope, string name) : Attribute { }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class ComponentExportAttribute(string name) : Attribute { }
            [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public sealed class WitPostReturnAttribute(string scope, string name) : Attribute { }
        }
        """;

    internal const string Usings =
        "using System.Diagnostics; using System.Runtime.InteropServices.JavaScript; using System.Runtime.InteropServices.WebAssembly;\n";
}
