# LAY-003: Full Tables and Complex Layout

- **Status:** verified
- **Milestone:** M8
- **Dependencies:** LAY-001, LAY-002, API-001, API-002, CNF-001, CNF-002
- **Normative References:** ISO 32000-2 §12.3.2 (destinations), §12.6.4.2 (go-to actions), §14.7.2 (structure hierarchy, `IDTree`), §14.8.4.8 (table structure types), §14.8.5.7 (table attributes), ISO 14289-1 §7.5, ISO 14289-2 §8.2.5, §8.8

## Summary

Tables gain footers, captions, summaries, header associations, vertical alignment, cell borders and rows that split over pages. Documents gain internal links, underlines, italic text, and widow and orphan control.

## Requirements

- **LAY-003/R1** *(unit, validator:verapdf)*: A `Table` shall support `Caption`, `Summary`, `FooterRows` and `RepeatFooterRows`, and a `TableCell` shall support `HeaderId` and `Headers`. Tags shall be `Table` › `Caption`, `THead`, `TBody`, `TFoot`, in this order. `Summary` shall be written as the `/Summary` table attribute. `HeaderId` shall be written as `/ID` of a `TH` element, listed in `/IDTree` of the `/StructTreeRoot`, and `Headers` as the `/Headers` table attribute. The output shall pass veraPDF `ua1` and `ua2`.
- **LAY-003/R2** *(unit, validator:mutool)*: A cell shall support `VerticalAlign` (`Top`, `Middle`, `Bottom`) and a `Border` that replaces the table lines on its edges. A row that does not fit on a page of its own shall continue on the next pages without losing content.
- **LAY-003/R3** *(unit, validator:verapdf, validator:qpdf)*: A `Link` with `TargetId` shall add annotations with a `GoTo` action to the page and `/XYZ` position of the block with that `Id`; with PDF/UA-2 the action shall also name the structure element (`/SD`). `TextStyle.Underline` shall draw lines under text as artifacts. The output shall pass veraPDF `2b`, `ua1`, `4` and `ua2` and `qpdf --check`.
- **LAY-003/R4** *(unit)*: A paragraph that is split across pages shall keep at least `Orphans` lines before the break and `Widows` lines after it. Both are 2 if not set.
- **LAY-003/R5** *(unit, validator:qpdf, validator:verapdf, validator:mutool)*: The new properties shall be part of the JSON form and schema. A multi-page document that uses all of R1 to R4 shall render to the same bytes from C# and from JSON, pass veraPDF `2b`, `ua1`, `4` and `ua2` and `qpdf --check`, and render with `mutool draw` without warnings.

## Table Rules

These rules extend [LAY-002](LAY-002-tables-lists-links-outlines.md). They replace its rule that a row taller than a page is placed as it is.

- **Sections:** the first `HeaderRows` rows are the header and the last `FooterRows` rows are the footer. A `RowSpan` cannot leave its section. A count that does not fit the rows is reported (`SPDF-LAY-007`) and clipped.
- **Footer:** it follows the last body row. With `RepeatFooterRows` it is also on every page before that; those copies are artifacts and only the last one is tagged. Footer rows take no alternate row background.
- **Caption:** it is above the table on its first page only, and moves with the header and the first body rows. It is as wide as the table, or wider if its text needs that and the area has room.
- **Caption style:** the caption takes the paragraph styles and its own. The table's cell styles do not apply to it.
- **Summary:** a description of the table's layout for screen readers. It is not painted.
- **Header cells:** cells in header rows (`/Scope /Column`), cells in header columns (`/Scope /Row`) and every cell with a `HeaderId` are `TH`. A `HeaderId` outside header rows and header columns gets `/Scope` `Row`.
- **Header associations:** a `HeaderId` is unique in the document. `Headers` names `HeaderId`s of the same table. A duplicate or unknown name is reported (`SPDF-LAY-008`) and left out.
- **Vertical alignment:** it places the content of a cell in the height of its rows. Cells of a split row are aligned at the top.
- **Cell border:** it is drawn around the cell and replaces the outer border, row lines and column lines along its edges. A width of 0 removes them.
- **Splitting a row:** only when the row, or the rows joined by a `RowSpan`, do not fit on a page that holds nothing but the caption, header and repeated footer, or cannot otherwise stay with the heading or `KeepWithNext` block above it. Among joined rows, a row that fits a page is not cut through. Text is cut between lines and other blocks move to the next page as a whole. Each part has the full cell padding, and all parts of a cell are one `TH` or `TD`. Content that cannot be cut and is taller than a page is placed and reported (`SPDF-LAY-001`).

## Link Rules

- A `Link` has either a `Uri` or a `TargetId`. Both or neither is reported (`SPDF-LNK-001`) and the text is painted as plain text.
- `Id` is allowed on every block. An `Id` is unique in the content of all sections; a duplicate is reported (`SPDF-LNK-002`) and the first block keeps it. Blocks in page headers and footers cannot be targets.
- A `TargetId` with no block is reported (`SPDF-LNK-002`) and the text is painted as plain text. A block that paints nothing cannot be reached; the link then has no annotation and is reported.
- The destination is the top-left corner of the first part of the block; in a repeated footer, of its tagged copy.

## Text Rules

- `Underline` is off unless a style turns it on; links are not underlined by default. The position and thickness come from the font's `post` table.
- `FontStyle` `Italic` uses `RenderOptions.DefaultItalicFont` for text without a `FontFamily`. `Emphasis` is italic. Bold text keeps the bold font, because there is no bold italic default. Italic text is never synthesized.
- `Widows` and `Orphans` apply to paragraphs. A value of 1 turns the rule off. Where a page is too small for both rules, the lines that fit are placed. A value below 1 is reported (`SPDF-LAY-003`).

## Diagnostics

| Code | Severity | Meaning |
|---|---|---|
| `SPDF-LAY-008` | Error | A `HeaderId` is used twice, or `Headers` names no header cell of the table. |
| `SPDF-LNK-002` | Error | A block `Id` is used twice, or a `TargetId` leads nowhere. |

## Non-Goals

- Balancing columns, rotated cell text, repeating the caption on continued pages.
- Destinations to a page number or to a place inside a block.
- Synthesized italic and a bold italic default font.
