# System.Net.Requests

`System.Net.Requests` provides `WebRequest`, `HttpWebRequest` and
`HttpWebResponse`, `WebProxy`, the request cache policies, and `WebClient`, for
applications and libraries that still use the legacy request APIs.

`HttpWebRequest` sends through `System.Net.Http`, following redirects and
keeping cookies itself. Use the asynchronous methods: waiting synchronously on
the network, FTP, file requests, system proxy discovery, and settings the host's
HTTP transport cannot honor (such as client certificates, certificate callbacks
or an explicit proxy) throw `PlatformNotSupportedException` before anything is
sent.

`System.Net.Requests` is part of NetWasm.App, the framework every
`net10.0-netwasm` project (and the deprecated `netwasm0.1`) references, so a
project uses it with no package reference. It is built from this directory into
the NetWasm.App.Ref and NetWasm.App.Runtime packs and keeps .NET's
`System.Net.Requests` assembly identity.
