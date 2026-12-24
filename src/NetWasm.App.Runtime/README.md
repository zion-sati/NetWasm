# NetWasm.App.Runtime

`NetWasm.App.Runtime` carries the implementations of NetWasm.App, the framework libraries of the
NetWasm target frameworks: System.Collections, System.Linq, System.Text.Json, System.Xml, System.Net.Http and the
rest of the assemblies the .NET shared framework places outside System.Private.CoreLib. They are IL, so one
package serves wasm32 and wasm64.

A library NetWasm does not change is .NET's own assembly, unmodified and signed by Microsoft. The others are built from
.NET's source with NetWasm's changes. Both are under the MIT license; `licenses/dotnet-runtime` has the notices.

The assemblies are under `framework/`, outside NuGet's asset folders: C# compiles against
`NetWasm.App.Ref`, and this package's `buildTransitive` targets list the implementations for the NetWasm
compiler, which compiles the ones a program reaches into its module.

The NetWasm SDK references this package implicitly for a NetWasm build.
