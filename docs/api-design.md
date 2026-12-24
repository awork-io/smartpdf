# Public API Design

SmartPdf is designed to be **equally ergonomic for C# developers and AI coding agents**: one canonical declarative form, pure immutable data, 1:1 JSON parity, and machine-actionable diagnostics.

## Design Rules

1. **One canonical API form.** Use `new` records with `init` properties and C# collection expressions (`[...]`). Do not add a parallel nested fluent lambda DSL or `using static` factory DSL.
2. **Binary-safe records.** Allow at most **one** positional parameter (the primary content, e.g. `new Paragraph("Hello")`, `new Heading(1, "Title")`). All optional settings are `init` properties.
3. **Structural collection equality.** Use `NodeList<T>` (with `[CollectionBuilder]`, never null, structural `Equals`/`GetHashCode`) instead of `ImmutableArray<T>` (which compares by reference and throws on `default`).
4. **No CSS engine.** Styling has three clear levels and zero selectors:
   - Text properties (`FontFamily`, `FontSize`, `Color`, `LineHeight`, `LetterSpacing`) inherit down the tree; box properties (`Padding`, `Margin`, `Border`, `Background`) never inherit.
   - `Theme` sets defaults per semantic node type.
   - Named styles (`Theme.Styles`, picked with `StyleName`) win over the theme and inherited styles; inline `Style` overrides win last.
   - Style properties are nullable (`null` = inherit); resolved values live in a separate non-nullable `ResolvedStyle` shown in `LayoutReport`.
5. **Typed units.** `Length` struct (`Length.Mm(20)`, `Length.In(1)`); a C# `double` converts to points (`FontSize = 9.5`). In JSON, a number means points (`12`) and a string supports units (`"20mm"`). Table columns use `TableTrack.Fr(1)`, `TableTrack.Pt(80)`, `TableTrack.Auto`; in JSON `"1fr"`, `80`, `"auto"` or `{"width": "1fr", "align": "End"}`.
6. **Semantic nodes drive PDF/UA tagging.**
   - Tagged nodes: `Heading`, `Paragraph`, `List`, `Table`, `Figure` / `Image`, `Link`, `Strong`, `Emphasis`, `Code`.
   - Layout-only containers (no structure tag): `Row`, `Column`, `Box`, `Spacer`.
   - `Document.Title`, `Document.Language`, and `Image.Alt` are `required` (use `AltText.Decorative` to explicitly opt out as an artifact).
7. **Pagination hints are properties, not wrapper nodes.** `KeepTogether`, `KeepWithNext`, `BreakBefore`, `Widows`, `Orphans` live directly on block nodes.
8. **Sections own page setup, headers, and footers.** Headers and footers are automatically tagged as pagination `/Artifact`s. `PageNumber` and `PageCount` are inline field nodes resolved via fixed-point layout passes (with a bounded pass limit).
9. **Named resources & safe JSON.** `Document.Resources` maps logical names (e.g. `"logo"`, `"body-font"`) to resource sources. In JSON mode, resource resolution is **deny-by-default** unless the host supplies an `IResourceResolver` — agent-generated JSON can never read arbitrary disk paths or URLs.
10. **Vector escape hatch.** `Canvas` holds a serializable vector display list (`Path`, `Rect`, `Line`, `Circle`, transforms, fills, strokes) with a `ViewBox`. SVG import targets this same display list.

## Canonical C# Example

```csharp
var doc = new PdfDocument
{
    Title = "Invoice 2026-0042",
    Language = "en-US",
    Conformance = [ConformanceProfile.PdfA3b, ConformanceProfile.PdfUA1],
    Sections =
    [
        new Section
        {
            Page = new PageSetup { Size = PageSize.A4, Margin = Edges.All(Length.Mm(20)) },
            Footer = new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]),
            Content =
            [
                new Heading(1, "Invoice 2026-0042"),
                new Paragraph(["Due ", new Strong("31 Jan 2027")]),
                new Table(
                [
                    new TableRow(["Item", "Qty", "Amount"]),
                    new TableRow(["Consulting", "12", "1,440.00 €"]),
                ])
                {
                    Columns = [TableTrack.Fr(1), TableTrack.Pt(60), TableTrack.Pt(80) with { Align = TextAlign.End }],
                    HeaderRows = 1,
                },
                new List(["Payable within 14 days", "Quote the invoice number"]) { Ordered = true },
                new Paragraph(["Questions? ", new Link("billing@example.com") { Uri = "mailto:billing@example.com" }]),
                new Image("logo") { Alt = "Company logo", Width = Length.Mm(40) },
            ],
        },
    ],
};

RenderResult result = SmartPdfRenderer.Render(doc);
// result.Pdf         -> ReadOnlyMemory<byte>
// result.Diagnostics -> NodeList<Diagnostic>
// result.Layout      -> LayoutReport
```

## JSON Parity & Schema Contract

- Polymorphic nodes use a `"type"` discriminator over a closed hierarchy.
- JSON shorthand is another spelling of the same records, not a second model: a string in `inlines` is a text run, a string in `cells` is a cell, and `"text"` replaces `inlines` or `content` on paragraphs, headings, list items and cells. `ToJson` writes the string forms.
- C# records are the single source of truth. `schema/smartpdf.schema.json` is generated from the C# model and **drift-tested in CI**.
- **Parity invariant:** `Render(doc).Pdf` and `Render(FromJson(ToJson(doc))).Pdf` must produce **byte-identical** output.

## Diagnostics & Layout Telemetry

Every `Diagnostic` carries:
- `Code` (stable identifier, e.g. `SPDF-UA-001`)
- `Severity` (`Error`, `Warning`, `Info`)
- `Path` (JSON Pointer, e.g. `/sections/0/content/3`, identical for C# and JSON inputs)
- `Message` (concise human description)
- `FixHint` (concrete remediation for humans and agents)
- `RequirementId` (optional spec link, e.g. `CNF-001/R4`)

`LayoutReport` exposes per-page boxes with `NodePath`, `Bounds` (in points), `BreakReason`, `Overflow`, and `ResolvedFont`, letting agents and tests inspect layout without OCR or screenshots.
