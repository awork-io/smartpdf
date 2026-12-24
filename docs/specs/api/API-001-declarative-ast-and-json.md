# API-001: Declarative AST, JSON Parity & JSON Schema

- **Status:** implemented
- **Milestone:** M2
- **Dependencies:** none
- **Normative References:** RFC 8259 (JSON), RFC 6901 (JSON Pointer), JSON Schema 2020-12

## Summary

Defines the public document model (`SmartPdf.Core.Model`) and its JSON form (`SmartPdf.Core.Json`). The C# records are the single source of truth; the JSON serializer and the schema follow them.

## Requirements

- **API-001/R1** *(unit)*: The model shall be immutable records with `init` properties and at most one positional record parameter, `NodeList<T>` collections with structural equality, and typed units (`Length`, `Edges`, `PageSize`, `Color`, `TextAlign`, `Border`, `TextStyle`, `BoxStyle`, `Theme`). `Heading` takes its level and its content as constructor arguments.
- **API-001/R2** *(unit)*: The model shall provide `PdfDocument` (required `Title` and `Language`), `Section` (page setup, header, footer, content), the block nodes `Heading`, `Paragraph`, `Row`, `Column`, `Box`, `Spacer`, `Divider` and `Image` (required `Alt`), and the inline nodes `TextRun`, `Strong`, `Emphasis`, `PageNumber` and `PageCount`. A `string` converts to a `TextRun`. Pagination hints live on `BlockNode`.
- **API-001/R3** *(unit)*: Resources shall be referenced by logical name through `ResourceMap`. External locations shall be read only by a host `IResourceResolver`; the default, `DenyAllResourceResolver`, reads nothing.
- **API-001/R4** *(unit)*: `SmartPdfJson` shall serialize the model with source-generated `System.Text.Json`, a `"type"` discriminator for nodes and resources, lengths as points or unit strings, colors as hex strings, and lossless round-trip equality. Absent properties shall keep their C# defaults. Invalid input (unknown, duplicate, missing or `null` values) shall be rejected, and `TryFromJson` shall report it as a diagnostic with a JSON Pointer path.
- **API-001/R5** *(unit)*: The JSON Schema shall be generated from the serializer contract, be deterministic, and match the committed `schema/smartpdf.schema.json` verbatim.

## Non-Goals

- Value validation beyond the JSON shape (for example heading level range or unknown resource names). Preflight and layout report these as diagnostics.
- Tables, lists, links, canvas and named styles.
- Loading files or URLs in the engine.
