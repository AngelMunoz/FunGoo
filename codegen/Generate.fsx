// Generates the FunGoo F# helper surface from the Goo public API.
// Plan: docs/codegen-plan.md. Run: dotnet fsi codegen/Generate.fsx
// Preconditions: none beyond NuGet access. The script reflects over the
// published Goo and Goo.Widgets packages pinned below (transitive
// dependencies resolve through NuGet), so the generated surface matches the
// packages the projects compile against. The Goo and goo-widgets submodules
// are a source reference only; they pin an SDK patch the local machine may
// not have (global.json rollForward: disable), so they are not built here.
// The reflection scans below are the single source of truth: new Goo setters,
// children-bearing widgets, Try methods and implicit operators flow through
// on the next run. Generated files overwrite idempotently.
#r "nuget: Fabulous.AST, 2.0.0-pre08"
// Bump these two together with the PackageReference versions on each sync.
// The Goo.Widgets version repeats at the packageDll call below: the #r only
// restores the package, the call loads it for reflection.
#r "nuget: Goo, 0.34.0"
#r "nuget: Goo.Widgets, 0.24.0"

// Widgets scan switch: empty = skip the Goo.Widgets scan. The #r line
// above only restores the package into the cache; the assembly is loaded
// below only when this value is set. Goo.Widgets 0.24.0 cannot load
// against Goo 0.34.0 (it references the removed Goo.Callback type), so the
// scan stays off until a Goo 0.34.0-compatible widget package is available.
let widgetsVersion = ""

open System
open System.IO
open System.Reflection
open Fabulous.AST
open type Fabulous.AST.Ast

module SyntaxOak = Fantomas.Core.SyntaxOak

open Fantomas.FCS.Text

// ---------------------------------------------------------------------------
// Reflection scans
// ---------------------------------------------------------------------------

let gooAsm = typeof<Goo.Container>.Assembly

let exportedTypes =
  try
    gooAsm.GetExportedTypes() |> Array.filter(fun t -> not(isNull(box t)))
  with :? ReflectionTypeLoadException as e ->
    e.Types |> Array.filter(fun t -> not(isNull(box t)))

// Goo.Widgets, restored into the global package cache by the nuget reference
// above but loaded lazily by fsi: no compiled code in this script names a
// widget type, so nothing pulls the assembly in. Load it from the cache by
// package identity instead; this keeps the generator decoupled from any
// concrete widget type name.
let nugetRoot =
  let configured = Environment.GetEnvironmentVariable("NUGET_PACKAGES")

  if String.IsNullOrEmpty configured then
    Path.Combine(
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
      ".nuget",
      "packages"
    )
  else
    configured

let packageDll (packageId: string) (version: string) =
  let libDir =
    Path.Combine(nugetRoot, packageId.ToLowerInvariant(), version, "lib")

  Directory.GetDirectories(libDir)
  |> Array.choose(fun tfmDir ->
    let m =
      System.Text.RegularExpressions.Regex.Match(
        Path.GetFileName(tfmDir),
        @"^net(\d+)"
      )

    if m.Success then
      Some(int m.Groups[1].Value, Path.Combine(tfmDir, packageId + ".dll"))
    else
      None)
  |> Array.sortByDescending fst
  |> Array.tryPick(snd >> fun dll -> if File.Exists dll then Some dll else None)
  |> Option.defaultWith(fun () ->
    failwith
      $"package %s{packageId} %s{version} is not restored under %s{libDir}")

let widgetsAsm =
  if String.IsNullOrEmpty widgetsVersion then
    None
  else
    Some(Assembly.LoadFrom(packageDll "Goo.Widgets" widgetsVersion))

let widgetTypes =
  match widgetsAsm with
  | None -> [||]
  | Some asm ->
    asm.GetExportedTypes()
    |> Array.filter(fun t ->
      not(isNull(box t)) && t.IsValueType && not t.IsEnum)
    |> Array.sortBy(fun t -> t.FullName)

let instanceFlags =
  BindingFlags.Public ||| BindingFlags.Instance ||| BindingFlags.DeclaredOnly

let allFlags =
  BindingFlags.Public
  ||| BindingFlags.Static
  ||| BindingFlags.Instance
  ||| BindingFlags.DeclaredOnly

let isInitOnly(methodInfo: MethodInfo) =
  methodInfo.ReturnParameter.GetRequiredCustomModifiers()
  |> Array.exists(fun m ->
    m.Name = "IsExternalInit"
    || m.FullName = "System.Runtime.CompilerServices.IsExternalInit")

/// Types with a public instance Children : IList<Blob> property.
let childrenTypes =
  exportedTypes
  |> Array.filter(fun t ->
    t.GetProperties(instanceFlags)
    |> Array.exists(fun p ->
      p.Name = "Children"
      && p.PropertyType.IsGenericType
      && p.PropertyType.GetGenericTypeDefinition().Name = "IList`1"
      && p.PropertyType.GetGenericArguments()[0] = typeof<Goo.Blob>))
  |> Array.sortBy(fun t -> t.Name)

/// Public instance properties with a real (non-init-only) setter, grouped by type.
/// Generic type definitions are skipped (e.g. State<T>): their type
/// parameters have no FullName and FunGoo extensions cannot declare new F#
/// type parameters for them.
let setterGroups =
  exportedTypes
  |> Array.choose(fun t ->
    if t.IsGenericTypeDefinition then
      None
    else
      let props =
        t.GetProperties(instanceFlags)
        |> Array.filter(fun p ->
          // Indexer properties (Item with index parameters) have no fluent
          // setter shape: skip them. The Children property is also excluded:
          // Children.g owns that name (D14, D17).
          p.Name <> "Children"
          && p.GetIndexParameters().Length = 0
          && match p.GetSetMethod() with
             | null -> false
             | setter -> not(isInitOnly setter))
        |> Array.sortBy(fun p -> p.Name)

      if props.Length = 0 then None else Some(t, props))
  |> Array.sortBy(fun (t, _) -> t.Name)

/// Public Try* methods with exactly one out parameter, excluding Deconstruct-style
/// compiler sugar. Returns (type, method, outParameter).
/// Generic type definitions are skipped (e.g. Context<T>.TryRead): their type
/// parameters have no FullName and FunGoo extensions cannot declare new F#
/// type parameters for them.
/// The return must be bool, or an enum with a Success member (e.g.
/// ImageSource.TryDecode returns ImageDecodeStatus): the voption wrapper
/// branches on success, so other return shapes have no wrapper form here.
let tryMethods =
  exportedTypes
  |> Array.collect(fun t ->
    if t.IsGenericTypeDefinition then
      [||]
    else
      t.GetMethods(allFlags)
      |> Array.choose(fun m ->
        if m.IsSpecialName || not(m.Name.StartsWith("Try")) then
          None
        else
          let outs = m.GetParameters() |> Array.filter(fun p -> p.IsOut)

          match outs with
          | [| out |] when
            not(out.ParameterType.GetElementType().IsGenericParameter)
            && (m.ReturnType = typeof<bool>
                || (m.ReturnType.IsEnum
                    && Enum.GetNames(m.ReturnType) |> Array.contains "Success"))
            ->
            Some(t, m, out)
          | _ -> None))
  |> Array.sortBy(fun (t, m, _) -> t.Name, m.Name)

/// Implicit conversion operators across the surface: (fromType, toType).
/// Operators on generic type definitions are skipped (e.g. State<T> to T):
/// a conversion through a type parameter has no F# helper shape here.
let implicitOperatorPairs =
  exportedTypes
  |> Array.collect(fun t ->
    if t.IsGenericTypeDefinition then
      [||]
    else
      t.GetMethods(allFlags)
      |> Array.choose(fun m ->
        if m.Name <> "op_Implicit" then
          None
        else
          match m.GetParameters() with
          | [| from |] when
            not(from.ParameterType.IsGenericParameter)
            && not(m.ReturnType.IsGenericParameter)
            ->
            Some(from.ParameterType, m.ReturnType)
          | _ -> None))
  |> Array.distinct
  |> Array.sortBy(fun (from, to_) -> to_.Name, from.Name)

/// Public instance members typed Nullable<T>, grouped by widget struct.
/// Plain members need no generated members for a value: F# constructor
/// property assignment (`ActionButton(Content = "Reset")`) covers them,
/// including delegates. The generated members exist so a caller can also
/// clear a value back to the widget default.
let widgetNullableGroups =
  widgetTypes
  |> Array.choose(fun t ->
    let members =
      [|
        for f in t.GetFields(instanceFlags) do
          if
            not f.IsInitOnly
            && not f.IsLiteral
            && f.FieldType.IsGenericType
            && f.FieldType.GetGenericTypeDefinition() =
              typeof<Nullable<_>>.GetGenericTypeDefinition()
          then
            (f.Name, f.FieldType)

        for p in t.GetProperties(instanceFlags) do
          let setter = p.GetSetMethod()

          if
            not(isNull setter)
            && not(isInitOnly setter)
            && p.GetIndexParameters().Length = 0
            && p.PropertyType.IsGenericType
            && p.PropertyType.GetGenericTypeDefinition() =
              typeof<Nullable<_>>.GetGenericTypeDefinition()
          then
            (p.Name, p.PropertyType)
      |]
      |> Array.sortBy fst

    if members.Length = 0 then None else Some(t, members))
  |> Array.sortBy(fun (t, _) -> t.FullName)

// ---------------------------------------------------------------------------
// Type and identifier rendering
// ---------------------------------------------------------------------------

let camelCase(name: string) =
  if String.IsNullOrEmpty(name) || Char.IsLower name[0] then
    name
  else
    string(Char.ToLower name[0]) + name.Substring(1)

// Lowercase-initial member names would collide with the language when the
// field name lowercases to an F# keyword (e.g. Open -> open), or with an
// identifier the compiler reserves for future use (FS0046: Checked -> checked,
// Sealed -> sealed). Escape both classes.
let fsharpKeywords =
  set [
    "abstract"
    "and"
    "as"
    "assert"
    "base"
    "begin"
    "break"
    "checked"
    "class"
    "component"
    "constraint"
    "continue"
    "default"
    "delegate"
    "do"
    "done"
    "downcast"
    "downto"
    "elif"
    "else"
    "end"
    "exception"
    "extern"
    "false"
    "finally"
    "fixed"
    "for"
    "fun"
    "function"
    "global"
    "if"
    "in"
    "inherit"
    "inline"
    "interface"
    "internal"
    "lazy"
    "let"
    "match"
    "member"
    "module"
    "mutable"
    "namespace"
    "new"
    "not"
    "null"
    "of"
    "open"
    "or"
    "override"
    "private"
    "public"
    "rec"
    "return"
    "sealed"
    "select"
    "static"
    "struct"
    "then"
    "to"
    "true"
    "try"
    "type"
    "upcast"
    "use"
    "val"
    "virtual"
    "void"
    "when"
    "while"
    "with"
    "yield"
  ]

let widgetMemberName(memberName: string) =
  let name = camelCase memberName

  if Set.contains name fsharpKeywords then
    $"``%s{name}``"
  else
    name

// Setter value identifiers follow the same rule: a property such as End
// lowercases to an F# keyword, so the parameter name needs backticks.
let setterParamName(name: string) =
  let n = camelCase name

  if Set.contains n fsharpKeywords then $"``%s{n}``" else n

let rec fsType(t: Type) =
  if t = typeof<bool> then
    "bool"
  elif t = typeof<int> then
    "int"
  elif t = typeof<string> then
    "string"
  elif t = typeof<double> then
    "float"
  elif t = typeof<float32> then
    "float32"
  elif t = typeof<int64> then
    "int64"
  elif t = typeof<uint64> then
    "uint64"
  elif t.IsByRef then
    fsType(t.GetElementType())
  elif t.IsArray then
    (fsType(t.GetElementType())) + "[]"
  elif t.IsGenericType then
    let definition = t.GetGenericTypeDefinition()
    let name = definition.Name.Split('`')[0]

    let ns =
      if
        definition.Namespace = "System"
        || String.IsNullOrEmpty(definition.Namespace)
      then
        ""
      else
        definition.Namespace + "."

    let args = t.GetGenericArguments() |> Array.map fsType |> String.concat ", "
    $"{ns}{name}<{args}>"
  else
    t.FullName

// ---------------------------------------------------------------------------
// Emission: Fabulous.AST widgets

// The namespace-qualified F# identifier of one Goo type. Goo 0.16.0 moved the
// former optional packages into the assembly under sub-namespaces (e.g.
// Goo.SpellCheck.SpellCheckSession), so the bare "Goo.{Name}" prefix no
// longer resolves for every setter type.
let gooTypeOf(t: Type) : string =
  if isNull t.FullName then
    "Goo." + t.Name.Split('`')[0]
  else
    t.FullName.Replace('+', '.')

// ---------------------------------------------------------------------------

let headerFrom source moduleName (nowarnCodes: string list) =
  let nowarnLines =
    nowarnCodes
    |> List.map(fun code -> $"#nowarn \"%s{code}\"")
    |> String.concat "\n"

  let nowarnBlock = if nowarnCodes.IsEmpty then "" else $"\n%s{nowarnLines}\n"

  $"// GENERATED — DO NOT EDIT\n// %s{moduleName} generated by codegen/Generate.fsx from the %s{source} public surface.\n%s{nowarnBlock}"

let header moduleName (nowarnCodes: string list) =
  headerFrom "Goo" moduleName nowarnCodes

let widgetsDir =
  Path.Combine(__SOURCE_DIRECTORY__, "..", "FunGoo", "Widgets")
  |> Path.GetFullPath

let widgetsProjectDir =
  Path.Combine(__SOURCE_DIRECTORY__, "..", "FunGoo.Widgets") |> Path.GetFullPath

let writeFileTo dir fileName (content: string) =
  File.WriteAllText(Path.Combine(dir, fileName), content)
  printfn $"wrote %s{fileName} (%d{content.Length} chars)"

let writeFile fileName (content: string) =
  writeFileTo widgetsDir fileName content

/// Signature-type widget for a .fsi member slot or val.
let rec fsiType(t: Type) : WidgetBuilder<SyntaxOak.Type> =
  if t = typeof<bool> then
    LongIdent("bool")
  elif t = typeof<int> then
    LongIdent("int")
  elif t = typeof<string> then
    LongIdent("string")
  elif t = typeof<double> then
    LongIdent("float")
  elif t = typeof<float32> then
    LongIdent("float32")
  elif t = typeof<int64> then
    LongIdent("int64")
  elif t = typeof<uint64> then
    LongIdent("uint64")
  elif t.IsArray then
    Array(fsiType(t.GetElementType()))
  elif t.IsGenericType then
    let definition = t.GetGenericTypeDefinition()
    let name = definition.Name.Split('`')[0]

    let ns =
      if
        definition.Namespace = "System"
        || String.IsNullOrEmpty(definition.Namespace)
      then
        ""
      else
        definition.Namespace + "."

    let args = t.GetGenericArguments()

    if args.Length = 1 then
      AppPrefix($"{ns}{name}", fsType(args[0]))
    else
      // AppPrefix carries one type argument. Wider generics (Func<A, B>)
      // render whole through the string renderer, as member bodies do.
      LongIdent(fsType t)
  else
    LongIdent(t.FullName)

/// Signature member slot: `[<Extension>] static member inline Name: params -> ret`.
/// Built from a raw ValNode because the SignatureParameter attribute (ParamArray)
/// and the member-level Extension attribute are not exposed by the Val widget.
let fsiMemberSlot
  (name: string)
  (parameters: WidgetBuilder<SyntaxOak.Type> list)
  (returnType: WidgetBuilder<SyntaxOak.Type>)
  =
  let tn(s: string) = SyntaxOak.SingleTextNode(s, Range.Zero)

  let attributeNode = Attribute("Extension") |> Gen.mkOak

  let attributeList =
    SyntaxOak.AttributeListNode(tn "[<", [ attributeNode ], tn ">]", Range.Zero)

  let attributes =
    SyntaxOak.MultipleAttributeListNode([ attributeList ], Range.Zero)

  let leadingKeywords =
    SyntaxOak.MultipleTextsNode([ tn "static"; tn "member" ], Range.Zero)

  let inlineNode = SyntaxOak.SingleTextNode("inline", Range.Zero)

  let valNode =
    SyntaxOak.ValNode(
      None,
      Some attributes,
      Some leadingKeywords,
      Some inlineNode,
      false,
      None,
      tn name,
      None,
      Gen.mkOak(Funs([ Tuple(parameters) ], returnType)),
      None,
      None,
      Range.Zero
    )

  SigMember(EscapeHatch(valNode))

let renderFsiFileFrom
  source
  dir
  moduleName
  (types: WidgetBuilder<SyntaxOak.TypeDefn> seq)
  (valueSlots: WidgetBuilder<SyntaxOak.ValNode> seq)
  =
  let code =
    Oak() {
      Namespace("FunGoo") {
        Module(moduleName) {
          Open("System")
          Open("System.Runtime.CompilerServices")

          yield!
            (types
             |> Seq.map(fun t ->
               Ast.EscapeHatch(
                 SyntaxOak.ModuleDecl.TypeDefn(Gen.mkOak t)
                 : SyntaxOak.ModuleDecl
               )))

          yield!
            (valueSlots
             |> Seq.map(fun v ->
               Ast.EscapeHatch(
                 SyntaxOak.ModuleDecl.Val(Gen.mkOak v): SyntaxOak.ModuleDecl
               )))
        }
      }
    }
    |> Gen.mkOak
    |> Gen.run

  let content = headerFrom source moduleName [] + code

  // A signature file must parse in signature mode; fail loudly otherwise.
  let diagnostics =
    try
      Async.RunSynchronously(
        Fantomas.Core.CodeFormatter.ParseOakAsync(true, content)
      )[0]
      |> snd
    with :? Fantomas.Core.ParseException as e ->
      File.WriteAllText(Path.Combine(dir, $"{moduleName}.invalid.fsi"), content)

      failwith
        $"generated %s{moduleName}.g.fsi does not parse as a signature file: %s{e.Message}"

  if not diagnostics.IsEmpty then
    for d in diagnostics do
      eprintfn $"%s{moduleName}.g.fsi: %s{d}"

    File.WriteAllText(Path.Combine(dir, $"{moduleName}.invalid.fsi"), content)

    failwith $"generated %s{moduleName}.g.fsi is not a valid signature file"

  File.WriteAllText(Path.Combine(dir, $"{moduleName}.g.fsi"), content)
  printfn $"wrote %s{moduleName}.g.fsi"

let renderFsiFile
  dir
  moduleName
  (types: WidgetBuilder<SyntaxOak.TypeDefn> seq)
  (valueSlots: WidgetBuilder<SyntaxOak.ValNode> seq)
  =
  renderFsiFileFrom "Goo" dir moduleName types valueSlots

let extensionClass
  (name: string)
  (memberSpecs: 'a seq)
  (buildMember: 'a -> WidgetBuilder<SyntaxOak.MemberDefn>)
  =
  TypeDefn(name) {
    for spec in memberSpecs do
      buildMember spec
  }
  |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])



// ---------------------------------------------------------------------------
// Children.g.fs — seq and ParamArray members, re-setting Children (D14)
// ---------------------------------------------------------------------------

let childrenMember
  (t: Type)
  (attribute: string voption)
  (parameterType: string)
  =
  let childrenParameter =
    let parameter = ParameterPat("children", LongIdent(parameterType))

    match attribute with
    | ValueSome name -> parameter |> _.attributes([ Attribute(name) ])
    | ValueNone -> parameter

  // D14: re-set the Children property; never mutate the existing list.
  // The seq form copies into a fresh array so no caller sequence is aliased.
  let assignment =
    attribute
    |> ValueOption.map(fun _ -> "children")
    |> ValueOption.defaultValue "Seq.toArray children"

  Member(
    "Children",
    [
      ParenPat(
        TuplePat(
          [ ParameterPat("this", LongIdent(gooTypeOf t)); childrenParameter ]
        )
      )
    ],
    CompExprBodyExpr [
      OtherExpr(SetExpr("this.Children", assignment))
      OtherExpr("this")
    ],
    gooTypeOf t
  )
  |> _.attribute(Attribute("Extension"))
  |> _.toStatic()
  |> _.toInlined()

let childrenType(t: Type) =
  extensionClass
    $"{t.Name}Extensions"
    [ ValueNone, "seq<Goo.Blob>"; ValueSome "ParamArray", "Goo.Blob[]" ]
    (fun (attribute, parameterType) -> childrenMember t attribute parameterType)

let childrenFsiType(t: Type) =
  let slot
    (parameterType: WidgetBuilder<SyntaxOak.Type>)
    (paramAttribute: string voption)
    =
    let parameter =
      match paramAttribute with
      | ValueSome name ->
        (SignatureParameter("children", parameterType))
        |> _.attribute(Attribute(name))
      | ValueNone -> SignatureParameter("children", parameterType)

    fsiMemberSlot
      "Children"
      [ SignatureParameter("this", LongIdent(gooTypeOf t)); parameter ]
      (LongIdent(gooTypeOf t))

  TypeDefn($"{t.Name}Extensions") {
    slot (AppPrefix("seq", "Goo.Blob")) ValueNone
    slot (Array(LongIdent("Goo.Blob"))) (ValueSome "ParamArray")
  }
  |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])

// ---------------------------------------------------------------------------
// Setters.g.fs — fluent setters on the mutable Goo surface
// ---------------------------------------------------------------------------

let setterLikeMember
  (
    t: Type,
    memberName: string,
    paramName: string,
    paramType: string,
    rhs: string,
    structOptional: bool
  ) =
  let parameter =
    let name = if structOptional then $"?{paramName}" else paramName

    let pat = ParameterPat(name, LongIdent(paramType))

    if structOptional then
      pat |> _.attributes([ Attribute("Struct") ])
    else
      pat

  Member(
    memberName,
    [
      ParenPat(
        TuplePat([ ParameterPat("this", LongIdent(gooTypeOf t)); parameter ])
      )
    ],
    CompExprBodyExpr [
      OtherExpr(SetExpr($"this.{memberName}", rhs))
      OtherExpr("this")
    ],
    gooTypeOf t
  )
  |> _.attribute(Attribute("Extension"))
  |> _.toStatic()
  |> _.toInlined()

let nullableElement(p: PropertyInfo) =
  let pt = p.PropertyType

  if
    pt.IsGenericType
    && pt.GetGenericTypeDefinition() =
      typeof<Nullable<_>>.GetGenericTypeDefinition()
  then
    ValueSome(pt.GetGenericArguments()[0])
  else
    ValueNone

let seqElement(p: PropertyInfo) =
  let pt = p.PropertyType

  let isList =
    pt.IsGenericType
    && (pt.GetGenericTypeDefinition() =
          typeof<System.Collections.Generic.IList<_>>.GetGenericTypeDefinition()
        || pt.GetGenericTypeDefinition() =
          typeof<System.Collections.Generic.IReadOnlyList<_>>
            .GetGenericTypeDefinition())

  if pt.IsArray then ValueSome(pt.GetElementType())
  elif isList then ValueSome(pt.GetGenericArguments()[0])
  else ValueNone

/// Primary setter plus DSL lowering overloads (D17 seq). Goo 0.34 passes
/// Action/Func delegates directly, so no callback lowering is needed.
/// A Nullable<'T> property gets one struct-optional member instead of the
/// primary (D15): call with a value to set, with no argument to clear.
/// Each spec is (parameter name, parameter type text, .fsi type, assignment
/// right-hand side, struct-optional flag).
let setterSpecs(p: PropertyInfo) =
  let paramName = setterParamName p.Name

  let primary =
    nullableElement p
    |> ValueOption.map(fun elem -> [
      (paramName,
       fsType elem,
       fsiType elem,
       $"ValueOption.toNullable {paramName}",
       true)
    ])
    |> ValueOption.defaultValue [
      (paramName,
       fsType p.PropertyType,
       fsiType p.PropertyType,
       paramName,
       false)
    ]

  let seqSpecs =
    seqElement p
    |> ValueOption.map(fun elem -> [
      (paramName,
       $"seq<{fsType elem}>",
       AppPrefix("seq", fsType elem),
       $"Seq.toArray {paramName}",
       false)
    ])
    |> ValueOption.defaultValue []

  primary @ seqSpecs

// Grouped DSL setters (D9, D18): Element only, beside the one-to-one
// setters. Two struct-optional Length parameters; each side assigns
// ValueOption.toNullable so it can be set or cleared on its own.
let groupedSetter
  (t: Type, memberName: string, assignments: (string * string)[])
  =
  let parameters =
    assignments
    |> Array.map(fun (_, paramName) ->
      (ParameterPat($"?{paramName}", LongIdent(fsType typeof<Goo.Length>)))
      |> _.attributes([ Attribute("Struct") ]))
    |> Array.toList

  let body =
    (assignments
     |> Array.map(fun (prop, paramName) ->
       OtherExpr(
         SetExpr($"this.{prop}", $"ValueOption.toNullable {paramName}")
       ))
     |> Array.toList)
    @ [ OtherExpr("this") ]

  Member(
    memberName,
    [
      ParenPat(
        TuplePat(ParameterPat("this", LongIdent(gooTypeOf t)) :: parameters)
      )
    ],
    CompExprBodyExpr body,
    gooTypeOf t
  )
  |> _.attribute(Attribute("Extension"))
  |> _.toStatic()
  |> _.toInlined()

let groupedFsiSlot(t: Type, memberName: string, paramNames: string[]) =
  fsiMemberSlot
    memberName
    [
      yield SignatureParameter("this", LongIdent(gooTypeOf t))

      for paramName in paramNames do
        yield
          (SignatureParameter($"?{paramName}", fsiType typeof<Goo.Length>))
          |> _.attribute(Attribute("Struct"))
    ]
    (LongIdent(gooTypeOf t))

let groupedSetters(t: Type) =
  if t = typeof<Goo.Element> then
    [
      groupedSetter(t, "Size", [| "Width", "width"; "Height", "height" |])
      groupedSetter(
        t,
        "MinSize",
        [| "MinWidth", "minWidth"; "MinHeight", "minHeight" |]
      )
      groupedSetter(
        t,
        "MaxSize",
        [| "MaxWidth", "maxWidth"; "MaxHeight", "maxHeight" |]
      )
    ]
  else
    []

let groupedFsiSlots(t: Type) =
  if t = typeof<Goo.Element> then
    [
      groupedFsiSlot(t, "Size", [| "width"; "height" |])
      groupedFsiSlot(t, "MinSize", [| "minWidth"; "minHeight" |])
      groupedFsiSlot(t, "MaxSize", [| "maxWidth"; "maxHeight" |])
    ]
  else
    []

let setterType(t: Type, props: PropertyInfo[]) =
  let members =
    props
    |> Array.collect(fun p ->
      setterSpecs p
      |> List.map(fun (paramName, paramType, _, rhs, structOptional) ->
        setterLikeMember(t, p.Name, paramName, paramType, rhs, structOptional))
      |> List.toArray)
    |> Array.toList

  TypeDefn($"{t.Name}Extensions") {
    for memberDef in members @ groupedSetters t do
      memberDef
  }
  |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])

let setterFsiType(t: Type, props: PropertyInfo[]) =
  let slots =
    props
    |> Array.collect(fun p ->
      setterSpecs p
      |> List.map(fun (paramName, _, fsiParamType, _, structOptional) ->
        let parameter =
          let name = if structOptional then $"?{paramName}" else paramName

          let sp = SignatureParameter(name, fsiParamType)

          if structOptional then
            sp |> _.attribute(Attribute("Struct"))
          else
            sp

        fsiMemberSlot
          p.Name
          [ SignatureParameter("this", LongIdent(gooTypeOf t)); parameter ]
          (LongIdent(gooTypeOf t)))
      |> List.toArray)
    |> Array.toList

  TypeDefn($"{t.Name}Extensions") {
    for slot in slots @ groupedFsiSlots t do
      slot
  }
  |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])

// ---------------------------------------------------------------------------
// Interop.g.fs — voption wrappers for Try* out parameters and implicit helpers
// ---------------------------------------------------------------------------

// Goo 0.33 text hit-test methods (ElementHandle.TryGetTextPositionAt and
// friends) take `space` as an optional last parameter (D11). The wrapper
// emits it as [<Struct>] ?space so callers may omit it; an omitted value
// forwards the Goo default. Other optional parameters keep the old shape
// (required in the wrapper).
let isOptionalSpace(p: ParameterInfo) =
  p.IsOptional
  && p.Name = "space"
  && p.ParameterType.Name = "TextCoordinateSpace"

let optionalSpaceArg(p: ParameterInfo) =
  let defaultExpr =
    if p.ParameterType.IsEnum && not(isNull p.DefaultValue) then
      $"{fsType p.ParameterType}.{p.DefaultValue}"
    else
      $"Unchecked.defaultof<{fsType p.ParameterType}>"

  $"ValueOption.defaultValue {defaultExpr} {p.Name}"

// Internal out variable name: Goo 0.33 Color.TryParse has a normal parameter
// named `value`, so a mutable named `value` would shadow it in the body.
let tryCallArguments(m: MethodInfo) =
  m.GetParameters()
  |> Array.map(fun p ->
    if p.IsOut then PrefixAppExpr("&", "outValue")
    elif isOptionalSpace p then ConstantExpr(optionalSpaceArg p)
    else ConstantExpr(p.Name))

let tryCallCondition (target: string) (m: MethodInfo) =
  let callArguments = tryCallArguments m |> Array.toList

  if m.ReturnType = typeof<bool> then
    AppExpr(target, [ ParenExpr(TupleExpr callArguments) ])
  else
    let argStrings =
      m.GetParameters()
      |> Array.map(fun p ->
        if p.IsOut then "&outValue"
        elif isOptionalSpace p then optionalSpaceArg p
        else p.Name)
      |> String.concat ", "

    ConstantExpr $"{target}({argStrings}) = {fsType m.ReturnType}.Success"

let tryMember(t: Type, m: MethodInfo, out: ParameterInfo) =
  let normal = m.GetParameters() |> Array.filter(fun p -> not p.IsOut)
  let outType = fsType(out.ParameterType.GetElementType())

  Member(
    m.Name,
    [
      ParenPat(
        TuplePat [
          ParameterPat("this", LongIdent(gooTypeOf t))

          for p in normal do
            if isOptionalSpace p then
              (ParameterPat("?space", LongIdent(fsType p.ParameterType)))
              |> _.attributes([ Attribute("Struct") ])
            else
              ParameterPat(p.Name, LongIdent(fsType p.ParameterType))

        ]
      )
    ],
    CompExprBodyExpr [
      OtherExpr $"let mutable outValue = Unchecked.defaultof<{outType}>"

      OtherExpr(
        IfThenElseExpr(
          tryCallCondition $"this.{m.Name}" m,
          "ValueSome outValue",
          "ValueNone"
        )
      )
    ],
    $"{outType} voption"
  )
  |> _.attribute(Attribute("Extension"))
  |> _.toStatic()
  |> _.toInlined()

// .NET generic type names carry an arity suffix (Edges`1) that is invalid in
// helper identifiers; drop it.
let plainName(t: Type) = t.Name.Split('`')[0]

let implicitHelperName(fromType: Type, toType: Type) =
  let sourceName =
    plainName fromType
    |> _.Replace("Double", "Float")
    |> _.Replace("Int32", "Int")

  let targetName =
    plainName toType
    |> _.Replace("Double", "Float")
    |> _.Replace("Int32", "Int")
    |> camelCase

  $"{targetName}From{sourceName}"

// Implicit helpers are plain module functions: F# cannot overload them.
// Goo 0.33 has both Color directions (Goo.Color <-> System.Drawing.Color),
// which name alike (colorFromColor); keep the first per helper name.
let implicitOperators =
  implicitOperatorPairs |> Array.distinctBy(fun pair -> implicitHelperName pair)

// Try* methods split by binding: instance methods become extension members,
// static methods become plain module functions.
let instanceTryMethods =
  tryMethods |> Array.filter(fun (_, m, _) -> not m.IsStatic)

// Static Try* wrappers are plain module functions: F# cannot overload them.
// Goo 0.34 has three types with TryParse (Color, Length, VectorPath), each
// with a string and a ReadOnlySpan<char> overload, plus a sized VectorPath
// string overload. Name each helper by its target type and overload kind,
// and keep `tryParse` as the Color string alias.
let isCharSpan(t: Type) =
  t.IsGenericType
  && t.GetGenericTypeDefinition().FullName = "System.ReadOnlySpan`1"
  && t.GetGenericArguments().Length = 1
  && t.GetGenericArguments()[0] = typeof<char>

let isSpanTryMethod(m: MethodInfo) =
  let parameters = m.GetParameters()

  parameters.Length > 1
  && not parameters[0].IsOut
  && isCharSpan parameters[0].ParameterType

let isTextTryMethod(m: MethodInfo) =
  let parameters = m.GetParameters()

  parameters.Length > 1
  && not parameters[0].IsOut
  && (parameters[0].ParameterType = typeof<string> || isSpanTryMethod m)

let staticTextTryMethods =
  tryMethods |> Array.filter(fun (_, m, _) -> m.IsStatic && isTextTryMethod m)

let staticTryHelperName (t: Type) (m: MethodInfo) =
  let extraParameters =
    m.GetParameters() |> Array.filter(fun p -> not p.IsOut) |> Array.skip 1

  let spanSuffix = if isSpanTryMethod m then "Span" else ""
  let sizeSuffix = if extraParameters.Length = 0 then "" else "WithSize"

  $"{camelCase m.Name}{plainName t}{spanSuffix}{sizeSuffix}"

let staticTryHelpers =
  [|
    for (t, m, out) in staticTextTryMethods do
      let name = staticTryHelperName t m
      yield (name, t, m, out)

      if t = typeof<Goo.Color> && name = "tryParseColor" then
        yield ("tryParse", t, m, out)
  |]
  |> Array.sortBy(fun (name, _, _, _) -> name)

// Static Try* wrapper: plain module function, voption result.
let staticTryFunction
  (name: string, t: Type, m: MethodInfo, out: ParameterInfo)
  =
  let normal = m.GetParameters() |> Array.filter(fun p -> not p.IsOut)
  let outType = fsType(out.ParameterType.GetElementType())

  Function(
    name,
    [
      for p in normal do
        ParenPat(ParameterPat(p.Name, LongIdent(fsType p.ParameterType)))
    ],
    CompExprBodyExpr [
      OtherExpr $"let mutable outValue = Unchecked.defaultof<{outType}>"

      OtherExpr(
        IfThenElseExpr(
          tryCallCondition $"{gooTypeOf t}.{m.Name}" m,
          "ValueSome outValue",
          "ValueNone"
        )
      )
    ],
    $"{outType} voption"
  )
  |> _.toInlined()

let implicitHelper(fromType: Type, toType: Type) =
  // The annotated identity body relies on F# type-directed op_Implicit
  // insertion, which must be validated per pair by the smoke check. Pairs
  // that fail it get an explicit parse call instead.
  let body =
    if fromType = typeof<string> && toType = typeof<Goo.Color> then
      AppExpr("Goo.Color.Parse", [ ConstantExpr("value") ])
    else
      ConstantExpr("value")

  Function(
    implicitHelperName(fromType, toType),
    [ ParenPat(ParameterPat("value", LongIdent(fsType fromType))) ],
    body,
    fsType toType
  )
  |> _.toInlined()

let renderInterop() =
  let interopExtensionTypes =
    if instanceTryMethods.Length = 0 then
      []
    else
      [
        extensionClass
          "InteropExtensions"
          instanceTryMethods
          (fun (t, m, out) -> tryMember(t, m, out))
      ]

  let code =
    Oak() {
      Namespace("FunGoo") {
        Module("Interop") {
          Open("System")
          Open("System.Runtime.CompilerServices")

          for ext in interopExtensionTypes do
            ext

          for (name, t, m, out) in staticTryHelpers do
            staticTryFunction(name, t, m, out)

          for pair in implicitOperators do
            implicitHelper pair
        }
      }
    }
    |> Gen.mkOak
    |> Gen.run

  header "Interop" [ "3391" ] + code

let tryFsiSlot(t: Type, m: MethodInfo, _) =
  let normal = m.GetParameters() |> Array.filter(fun p -> not p.IsOut)

  let outParameter = m.GetParameters() |> Array.find(fun p -> p.IsOut)

  let outType = fsiType(outParameter.ParameterType.GetElementType())

  fsiMemberSlot
    m.Name
    [
      yield SignatureParameter("this", LongIdent(gooTypeOf t))

      for p in normal do
        if isOptionalSpace p then
          yield
            (SignatureParameter("?space", fsiType p.ParameterType))
            |> _.attribute(Attribute("Struct"))
        else
          yield SignatureParameter(p.Name, fsiType p.ParameterType)
    ]
    (AppPostfix(outType, "voption"))

let implicitHelperVal(fromType: Type, toType: Type) =
  Val(
    [ "val"; "inline" ],
    implicitHelperName(fromType, toType),
    Funs([ SignatureParameter("value", fsiType fromType) ], fsiType toType)
  )

let interopFsiTypes() =
  if instanceTryMethods.Length = 0 then
    []
  else
    [
      TypeDefn("InteropExtensions") {
        for (t, m, out) in instanceTryMethods do
          tryFsiSlot(t, m, out)
      }
      |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])
    ]

let staticTryVal(name: string, t: Type, m: MethodInfo, out: ParameterInfo) =
  let normal = m.GetParameters() |> Array.filter(fun p -> not p.IsOut)

  let outType = fsiType(out.ParameterType.GetElementType())

  Val(
    [ "val"; "inline" ],
    name,
    Funs(
      [
        for p in normal do
          SignatureParameter(p.Name, fsiType p.ParameterType)
      ],
      AppPostfix(outType, "voption")
    )
  )

// ---------------------------------------------------------------------------
// FunGoo.Widgets — optional-value setters for nullable widget members
// ---------------------------------------------------------------------------

let widgetNullableMember(t: Type, (memberName, memberType): string * Type) =
  let elementType = memberType.GetGenericArguments() |> Array.head

  Member(
    widgetMemberName memberName,
    [
      ParenPat(
        TuplePat [
          ParameterPat("this", LongIdent(t.FullName))

          (ParameterPat("?value", LongIdent(fsType elementType)))
          |> _.attributes([ Attribute("Struct") ])
        ]
      )
    ],
    CompExprBodyExpr [
      OtherExpr("let mutable copy = this")
      OtherExpr(SetExpr($"copy.{memberName}", "ValueOption.toNullable value"))
      OtherExpr("copy")
    ],
    t.FullName
  )
  |> _.attribute(Attribute("Extension"))
  |> _.toStatic()
  |> _.toInlined()

let widgetNullableFsiType(t: Type, members: (string * Type)[]) =
  TypeDefn($"{t.Name}Extensions") {
    for (memberName, memberType) in members do
      fsiMemberSlot
        (widgetMemberName memberName)
        [
          SignatureParameter("this", LongIdent(t.FullName))

          (SignatureParameter(
            "?value",
            fsiType(memberType.GetGenericArguments() |> Array.head)
          ))
          |> _.attribute(Attribute("Struct"))
        ]
        (LongIdent(t.FullName))
  }
  |> _.attributes([ Attribute("Extension"); Attribute("Sealed") ])

// ---------------------------------------------------------------------------
// Run
// ---------------------------------------------------------------------------

printfn
  "scans: %d children types, %d setter types (%d setters), %d try methods, %d implicits, %d widget nullable groups (%d members)"
  childrenTypes.Length
  setterGroups.Length
  (setterGroups |> Array.sumBy(fun (_, p) -> p.Length))
  tryMethods.Length
  implicitOperators.Length
  widgetNullableGroups.Length
  (widgetNullableGroups |> Array.sumBy(fun (_, f) -> f.Length))

Directory.CreateDirectory(widgetsDir) |> ignore

let childrenCode =
  Oak() {
    Namespace("FunGoo") {
      Module("Children") {
        Open("System")
        Open("System.Runtime.CompilerServices")

        for t in childrenTypes do
          childrenType t
      }
    }
  }
  |> Gen.mkOak
  |> Gen.run

writeFile "Children.g.fs" (header "Children" [] + childrenCode)

renderFsiFile
  widgetsDir
  "Children"
  [ for t in childrenTypes -> childrenFsiType t ]
  Seq.empty

let settersCode =
  Oak() {
    Namespace("FunGoo") {
      Module("Setters") {
        Open("System")
        Open("System.Runtime.CompilerServices")

        for group in setterGroups do
          setterType group
      }
    }
  }
  |> Gen.mkOak
  |> Gen.run

writeFile "Setters.g.fs" (header "Setters" [] + settersCode)

renderFsiFile
  widgetsDir
  "Setters"
  [ for group in setterGroups -> setterFsiType group ]
  Seq.empty

writeFile "Interop.g.fs" (renderInterop())

renderFsiFile
  widgetsDir
  "Interop"
  (interopFsiTypes())
  (Seq.append
    (staticTryHelpers
     |> Seq.map(fun (name, t, m, out) -> staticTryVal(name, t, m, out)))
    (implicitOperators |> Seq.map implicitHelperVal))

if String.IsNullOrEmpty widgetsVersion then
  printfn
    "widgets scan skipped: widgetsVersion is empty, FunGoo.Widgets/Widgets.g.* not written"
else
  Directory.CreateDirectory(widgetsProjectDir) |> ignore

  let widgetSettersCode =
    Oak() {
      Namespace("FunGoo") {
        Module("Widgets") {
          Open("System")
          Open("System.Runtime.CompilerServices")

          for (t, fields) in widgetNullableGroups do
            extensionClass $"{t.Name}Extensions" fields (fun f ->
              widgetNullableMember(t, f))
        }
      }
    }
    |> Gen.mkOak
    |> Gen.run

  writeFileTo
    widgetsProjectDir
    "Widgets.g.fs"
    (headerFrom "Goo.Widgets" "Widgets" [] + widgetSettersCode)

  renderFsiFileFrom
    "Goo.Widgets"
    widgetsProjectDir
    "Widgets"
    [ for group in widgetNullableGroups -> widgetNullableFsiType group ]
    Seq.empty

printfn "done"
