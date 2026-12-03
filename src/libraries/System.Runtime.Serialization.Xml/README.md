# System.Runtime.Serialization.Xml

`System.Runtime.Serialization.Xml` provides XmlDictionary and the XML dictionary
readers and writers (text, binary and canonical), the JSON reader and writer
from `JsonReaderWriterFactory`, `XmlObjectSerializer` for hand-written
serializers and `XmlSerializableServices`.

`DataContractSerializer`, `DataContractJsonSerializer` and
`XsdDataContractExporter` can be constructed and configured, but serializing,
deserializing and exporting need reflection and throw
`PlatformNotSupportedException` on NetWasm.

`System.Runtime.Serialization.Xml` is part of NetWasm.App, the framework every
`net10.0-netwasm` project (and the deprecated `netwasm0.1`) references, so a
project uses it with no package reference. It is built from this directory into
the NetWasm.App.Ref and NetWasm.App.Runtime packs and keeps .NET's
`System.Runtime.Serialization.Xml` assembly identity.
