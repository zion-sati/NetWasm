# Bounded custom attribute queries

Status: available.

NetWasm can resolve a custom attribute query during compilation when its target
is a type, an assembly or a module the compiler can name and its filter is known:
an attribute type, an interface attributes implement, or none. The resulting
program executes ordinary constructor calls and assignments for the selected
attributes. It does not need a runtime attribute database.

```csharp
using System.ComponentModel;
using System.Reflection;

[Description("An order")]
sealed class Order;

static class Example
{
    public static void Query()
    {
        bool present = typeof(Order).IsDefined(typeof(DescriptionAttribute), false);
        DescriptionAttribute? one = typeof(Order).GetCustomAttribute<DescriptionAttribute>();
        IEnumerable<DescriptionAttribute> many = typeof(Order).GetCustomAttributes<DescriptionAttribute>();
        object[] explicitFilter = typeof(Order).GetCustomAttributes(typeof(DescriptionAttribute), false);
    }
}
```

User-defined attribute classes are supported, including closed generic attributes
such as `LabelAttribute<int>`. A filter may also be an open generic attribute type,
such as `typeof(LabelAttribute<>)`: as on .NET, it finds every attribute whose type,
or a base of it, is an instance of it, and returns them as `Attribute[]`. Flags and
Description use the same query mechanism.
`DescriptionAttribute` also provides its ordinary constructors, protected
`DescriptionValue`, `Default`, equality, hashing and default-attribute behavior.
This does not imply support for `TypeDescriptor`, property-grid discovery or
automatic localization.

## Accepted calls and type provenance

| Call | Supported contract |
| --- | --- |
| `type.IsDefined(typeof(A), inherit)` | Returns existence without constructing attributes. |
| `type.GetCustomAttribute<A>([inherit])` | Returns one instance or null; multiple matches throw `AmbiguousMatchException`. |
| `type.GetCustomAttributes<A>([inherit])` | Returns the selected instances as an enumerable. |
| `type.GetCustomAttributes(typeof(A), inherit)` | Returns an array of selected instances. |
| Filtered non-generic `CustomAttributeExtensions` and `Attribute` helpers | The same bounds apply to singular, plural and existence overloads. |
| Filtered calls through `MemberInfo` or `ICustomAttributeProvider` | The receiver must still be proven to identify a type declaration. |
| `type.GetCustomAttributes(inherit)`, `Attribute.GetCustomAttributes(target[, inherit])` and the unfiltered extensions | Return every attribute: `object[]` from the target's own method, `Attribute[]` from the others. |
| A filter of `Attribute` or `object`, or an interface | Selects every attribute assignable to it. An interface filter is a target's own query (an array of the interface); `Attribute`'s statics and the extensions throw `ArgumentException` for it, as on .NET. |
| Assembly and module targets | `typeof(T).Assembly`, `Assembly.GetExecutingAssembly()`, `typeof(T).Module` and a known assembly's `ManifestModule`, through every overload, with any filter. An `Assembly` known only at run time is answered with one sealed attribute type as the filter (see the next section). |

`[inherit]` above denotes an optional overload argument. Omitted inheritance
arguments use the API's normal default of true. A runtime Boolean is allowed;
it selects between direct and inherited results for the same target and filter.

Accepted provenance includes `typeof(KnownType)`, unchanged local copies and
`typeof(T)` after closed generic specialization. A helper using `typeof(T)` can
therefore work for each supported specialization. A `Type` parameter of an
ordinary helper names no exact type; such a query is answered from the program's
run-time types instead, as the next section describes.

The compiler also recognizes a private instance readonly `Type` field initialized
directly from `typeof(T)` in the constructor's initial instruction prefix, before
other field initialization or the base-constructor call. Every constructor must
agree, and the defining assembly must contain no conflicting stores or address escapes.
`Nullable.GetUnderlyingType(field) ?? field` preserves a bounded enum target for
both enum and nullable-enum specializations. Readonly syntax alone is insufficient:
control flow that can bypass or revisit initialization makes the proof fail.

## Targets known only at run time

A query whose target is a `Type` the compiler cannot name is answered too, when
its filter is still one exact, closed attribute type: a `Type` parameter, a
lambda's argument, a field, a call's result, `obj.GetType()`, or
`flag ? typeof(A) : typeof(B)`.

```csharp
static readonly ConcurrentDictionary<Type, bool> Hidden = new();

static bool IsHidden(Type type) =>
    Hidden.GetOrAdd(type, static type => type.IsDefined(typeof(HiddenAttribute), inherit: true));
```

The compiler answers from the types the program already has at run time: the
types it names with `typeof`, allocates, or otherwise gives a `Type` object. The
query compares its target with each of those types that carries the filter
attribute, and answers as the compile-time query for that type would. Any other
type answers as a type without the attribute does: `false`, `null` or an empty
array. A null target throws as on .NET: `NullReferenceException` from an
instance method, and `ArgumentNullException` from `Attribute`'s statics and the
extensions.

The target must be typed `Type` or `Assembly`. A `MemberInfo` or
`ICustomAttributeProvider` that the compiler cannot prove to be a `Type`, such
as a `MethodInfo`, stays outside these bounds, and so does a `Module` known only
at run time.

### Assemblies known only at run time

A query on an `Assembly` the compiler cannot name, such as a library reading its
own version from an assembly it is handed, is answered when its filter is one
sealed attribute type:

```csharp
static string? Version(Assembly assembly) =>
    assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
```

This is how OpenAI's, System.ClientModel's and Azure.Core's clients build their
user-agent headers. The program's assemblies are a finite set the compiler
knows, so the query compares its target with the `Assembly` of each of them that
carries the attribute and that the program can hold at run time: one with a type
the program has at run time, the entry assembly where the program calls
`Assembly.GetEntryAssembly()`, and every assembly the program lists where it
calls `Assembly.Load` or `AppDomain.GetAssemblies()`. Any other assembly answers
as an assembly without the attribute does, and a null target throws as on .NET.
Every query form is answered: the generic extensions, `Attribute`'s statics and
`Assembly`'s own `IsDefined` and `GetCustomAttributes`.

The query keeps its run-time path, and the build warns `NW1019`, where its
filter takes more than one attribute type (it would construct every matching
attribute of every assembly), where the program creates an `Assembly` class of
its own (which answers the query itself), or where an attribute it selects
cannot be built.

## Semantics and retention

Selection honors attribute assignability, `AttributeUsage`, class inheritance and
multiplicity. Implemented interfaces do not contribute inherited attributes.
Filters may name an abstract attribute base class; matching derived attributes
are selected without constructing the filter itself. As on .NET, a type's query
with no filter, or a filter of `Attribute`, `object`, `SerializableAttribute` or
`ComImportAttribute`, also returns the attributes .NET synthesizes from the type's
flags (`SerializableAttribute`, `ComImportAttribute`); `StructLayoutAttribute` is
not one of them. Assemblies and modules have none.

Retrieval creates fresh attribute instances and argument arrays on each call.
Constructors and named field/property assignments execute normally, including
their side effects and exceptions. Enumerating one returned result again reuses
its instances. Singular retrieval constructs its matches before reporting
ambiguity. Constructor exceptions propagate directly; property-setter failures
have the normal `CustomAttributeFormatException` and `TargetInvocationException`
wrapping.

Serialized arguments can contain primitives, strings, enums, Type values, null,
boxed values and one-dimensional arrays permitted by custom attribute metadata.
The reachable code in user constructors and setters must also fit the NetWasm
platform profile.

Retention follows reachable queries:

- No query adds no attribute-query metadata or construction code.
- `IsDefined` needs no attribute constructor, setter or construction payload.
- Retrieval retains selected materialization and its ordinary executable
  dependencies. Unrelated attributes are not retained merely because they exist.
- Constant `inherit: false` excludes base-only results. A runtime inheritance
  argument can retain both bounded result paths.
- A query on a target known only at run time constructs its filter attribute
  only for the run-time types, or the assemblies, that carry it, and adds no type
  to the program.
- A query with no filter, or a filter that is not sealed, constructs every
  matching attribute on its target. Where one of those, an attribute the program
  never names, cannot be built at compile time, the query keeps its fallback.

## Validating an object's properties

`System.ComponentModel.DataAnnotations.Validator` validates an object's
properties, or one property, against their validation attributes:
`TryValidateObject`, `ValidateObject`, `TryValidateProperty`,
`ValidateProperty`, their async forms, and a `ValidationContext`'s
`DisplayName` from a `[Display]` on its member.

```csharp
sealed class Order
{
    [Required] public string? Customer { get; set; }
    [Range(1, 100)] public int Quantity { get; set; }
}

var order = new Order { Quantity = 0 };
var results = new List<ValidationResult>();
bool valid = Validator.TryValidateObject(order, new ValidationContext(order), results, validateAllProperties: true);
// false: "The Customer field is required.", "The field Quantity must be between 1 and 100."
```

.NET finds the properties and their attributes through `TypeDescriptor`. NetWasm
builds them into the program instead, for each of the program's run-time types
(as [above](#targets-known-only-at-run-time)) that carries a
`ValidationAttribute` on itself, or a `ValidationAttribute` or `[Display]` on a
property: those of its public instance properties, most-derived first, with
their types and validation and `[Display]` attributes, and a getter for each
that carries a `ValidationAttribute`, the only values `Validator` reads. An
override keeps the attributes of the declarations it overrides where their
`AttributeUsage` is inherited, and a later attribute of a type replaces an
earlier one unless the usage allows multiple, as `TypeDescriptor` merges them.
The results, their order and their messages are .NET's, and an exception from a
getter arrives wrapped in `TargetInvocationException` with .NET's message.

`TryValidateProperty` and `ValidateProperty` also check a member name and its
value's type against the type's other public instance properties, as .NET does;
their names and types are built in only where the program calls one of them.
Validation finds nothing on a type that carries no validation or `[Display]`
attribute: an object of one is valid, and `TryValidateProperty` on it accepts
any member name and value where .NET throws `ArgumentException` for an unknown
name or a value of the wrong type. The type-level attributes `TypeDescriptor`
adds from the interfaces a type implements are not read, and neither are those
of a `TypeDescriptionProvider` registered at run time, such as one for
`[MetadataType]`. `IValidatableObject.Validate` runs as on .NET.
`CustomValidationAttribute` looks its method up by name at run time and throws
`PlatformNotSupportedException` when it validates.

The table holds only the run-time types that carry those attributes, the
properties that carry them, and the others' names and types where the program
calls `TryValidateProperty` or `ValidateProperty`. A program that uses neither
`Validator` nor `ValidationContext` carries none of it; one that only validates
values against the attributes it passes (`TryValidateValue`) usually has no such
type, and its table is empty.

## Queries outside these bounds

A reachable call to one of these APIs outside the bounds compiles, and throws
`PlatformNotSupportedException` with a message naming the query when it runs, so
code that catches it, or never reaches it, keeps working, as a library built for
.NET Standard expects. The build warns `NW1019` for each such call, as well as
for a delegate, function pointer or expression tree that calls a query, naming
the method, the query, the reason and a fix (see
[diagnostics](diagnostics.md)). Such a query never silently returns incomplete
results, and nothing needs a preserve-everything option.

- Filters known only at run time, and targets known only at run time that are
  not typed `Type` or `Assembly`, such as a `MethodInfo`, a `Module` or an
  `ICustomAttributeProvider`.
- On an assembly known only at run time, a filter that is not one sealed
  attribute type, and any query in a program that creates its own `Assembly`
  class.
- On a target known only at run time, no filter, the catch-all `System.Attribute`
  or `object` filter, and interface filters: they would construct every attribute
  of every type the program has.
- Open generic targets, array/pointer/byref targets, and member and parameter
  targets, which only run-time member lookup reaches. Closed generic type
  declarations are eligible.
- Attribute query method handles and delegates; use a direct bounded call.
- `CustomAttributeData` discovery.

A query the program never reaches costs nothing. General runtime reflection and
runtime type discovery remain outside this feature. See [CoreLib/runtime compatibility](corelib-runtime.md)
for the wider platform boundary.
