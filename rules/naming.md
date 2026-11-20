# Naming

> **Required:** every member documented, every block braced, every change tested.
> [code-style.md](code-style.md) for style, [plugin.md](plugin.md) for the layout.

## C#

- **PascalCase** for types, members, constants and enum values. Private fields are `_camelCase`;
  constants and static readonly fields are PascalCase.
- **Project, namespace and folder** `Innovayse.Hostpanel.Plugins.<Name>`, the namespace equal to
  the folder. Tests are `Innovayse.Hostpanel.Plugins.<Name>.Tests`.
- **Assembly name** `Innovayse.Hostpanel.Plugins.<Name>`, the same as the project and the namespace.
- **Types** are named for the vendor concept, prefixed with the plugin name where a bare name
  would be ambiguous (`<Name>DomainName`, `<Name>ApiClient`). The entry point is
  `<Name>RegistrarPlugin`.
- **The vendor's message shapes** are plain value types in `Application/Protocol/` (the value tree, the commands and
  the reply the vendor answers, with the names of its commands and items); only the serialisation of them to and from
  XML lives in `Infrastructure/`, so the rules about commands and replies stay testable without HTTP. `Domain/` holds
  only pure rules of a registrar and knows no wire name.
- **Ports** are `I<Name>Api` and the like, in `Application/Interfaces/`.
- **No `*Request` or `*Response` suffix** on a type that is not a vendor wire shape.
- **Tests** are `Method_Scenario_Expectation`.

## The plugin id and the settings

- The plugin id in `plugin.json` is lower case letters, digits and single hyphens, and never
  changes once released: operators' stored settings are keyed by it.
- Setting keys in `plugin.json` are the keys the code reads, written once in a
  `*ConfigKeys` constant class. A setting is never renamed in a release; add a new one and read
  the old one as a fallback.

## JSON

The vendor's wire names are whatever the vendor defined; DTOs pin them with
`[JsonPropertyName]`. Anything this plugin itself puts on a wire to the host is camelCase.

## Values are never renamed

A renamed C# identifier must not change a stored or transmitted value (an enum is written by
name or by an explicit number, never by an accident of declaration order).
