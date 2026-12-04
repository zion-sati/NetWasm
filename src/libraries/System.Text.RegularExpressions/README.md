# System.Text.RegularExpressions

NetWasm.App.Ref carries .NET 11's regular-expression source generator for
`[GeneratedRegex]` declarations.

`System.Text.RegularExpressions` is part of NetWasm.App, the framework every
`net10.0-netwasm` project (and the deprecated `netwasm0.1`) references, so a
project uses it with no package reference. It is built from this directory into
the NetWasm.App.Ref and NetWasm.App.Runtime packs and keeps .NET's
`System.Text.RegularExpressions` assembly identity.
